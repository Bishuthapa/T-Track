using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Modules.Accounts.Entities;
using TTrack.API.Modules.Accounts.Queries;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Modules.Transactions.Services;
using TTrack.API.Platform;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Accounts.Services;

/// <summary>
/// Accounts and their derived balances (docs/modules/ACCOUNTS.md). Every read of <c>db.Accounts</c> goes through the
/// household + Shared/Private filter, so someone else's Private account is simply "not found".
/// </summary>
public sealed class AccountService(
    AppDbContext db,
    ILedgerQueries ledger,
    ITransactionMapper mapper,
    ICurrentMember current,
    IHouseholdInfo household) : IAccountService
{
    public async Task<IReadOnlyList<AccountDto>> ListAsync(bool includeArchived, CancellationToken ct)
    {
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => includeArchived || !a.IsArchived)
            .OrderBy(a => a.Type).ThenBy(a => a.Name)
            .ToListAsync(ct);
        return await ToDtosAsync(accounts, ct);
    }

    public async Task<AccountDetailDto> GetAsync(int id, CancellationToken ct)
    {
        var account = await FindAsync(id, ct);
        var today = (await household.GetAsync(ct)).Today;
        var first = new DateOnly(today.Year, today.Month, 1);
        var month = await ledger.InOutAsync(id, first, first.AddMonths(1).AddDays(-1), ct);
        var canDelete = CanManage(account) && !await EntriesIncludingDeleted(id).AnyAsync(ct);
        return new AccountDetailDto(await ToDtoAsync(account, ct), month.In, month.Out, canDelete);
    }

    public async Task<Paged<LedgerEntryDto>> LedgerAsync(int id, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct)
    {
        var account = await FindAsync(id, ct);
        (page, pageSize) = Paging.Clamp(page, pageSize);
        var (rows, total) = await ledger.PageAsync(id, account.OpeningBalance, from, to, page, pageSize, ct);

        var ids = rows.Select(r => r.TransactionId).ToList();
        var entries = await db.Transactions.AsNoTracking().Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        var dtos = (await mapper.ToDtosAsync(entries, ct)).ToDictionary(d => d.Id);
        return new Paged<LedgerEntryDto>(
            rows.Where(r => dtos.ContainsKey(r.TransactionId))
                .Select(r => new LedgerEntryDto(dtos[r.TransactionId], r.SignedAmount, r.Balance)).ToList(),
            total);
    }

    public async Task<BalanceDto> BalanceAsync(int id, DateOnly? asOf, CancellationToken ct)
    {
        var account = await FindAsync(id, ct);
        var movements = await ledger.MovementsAsync(ReportScope.Household, asOf, ct);
        return new BalanceDto(BalanceOf(account, movements, asOf), account.Currency, asOf);
    }

    public async Task<NetWorthDto> NetWorthAsync(ReportScope scope, DateOnly? asOf, CancellationToken ct)
    {
        var home = (await household.GetAsync(ct)).HomeCurrency;
        var me = current.RequireUserId();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.IncludeInNetWorth && (scope == ReportScope.Household || a.OwnerUserId == me))
            .ToListAsync(ct);
        var movements = await ledger.MovementsAsync(scope, asOf, ct);
        var balances = accounts.Select(a => (a.Currency, Balance: BalanceOf(a, movements, asOf))).ToList();

        var homeBalances = balances.Where(b => b.Currency == home).Select(b => b.Balance).ToList();
        return new NetWorthDto(
            home,
            homeBalances.Sum(),
            homeBalances.Where(b => b > 0).Sum(),
            -homeBalances.Where(b => b < 0).Sum(),
            balances.Where(b => b.Currency != home).GroupBy(b => b.Currency)
                .Select(g => new CurrencyTotalDto(g.Key, g.Sum(b => b.Balance)))
                .Where(c => c.Total != 0).OrderBy(c => c.Currency).ToList(),
            asOf is null ? 0 : accounts.Where(a => a.Currency == home && a.OpeningDate > asOf).Sum(a => a.OpeningBalance));
    }

    public async Task<AccountDto> CreateAsync(SaveAccountRequest request, CancellationToken ct)
    {
        var account = new Account { OwnerUserId = current.RequireUserId(), Visibility = request.Visibility };
        await CheckNameAsync(request.Name, account.OwnerUserId, null, ct);
        await CheckOpeningDateAsync(request.OpeningDate, null, ct);
        Apply(account, request);
        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(account, ct);
    }

    public async Task<AccountDto> UpdateAsync(int id, SaveAccountRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await LockToManageAsync(id, ct);
        // Only when it matters: the household owner may have given it the name of a Private account they can't see, and
        // its owner must still be able to change the other settings.
        if (request.Name.Trim() != account.Name || request.Visibility != account.Visibility)
            await CheckNameAsync(request.Name, account.OwnerUserId, id, ct);
        await CheckOpeningDateAsync(request.OpeningDate, id, ct);
        if (request.Currency != account.Currency && await EntriesIncludingDeleted(id).AnyAsync(ct))
            throw new AppValidationException("currency", "The currency can't change once the account has entries.");
        if (request.Visibility != account.Visibility) await ChangeVisibilityAsync(account, request, ct);

        Apply(account, request);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ToDtoAsync(account, ct);
    }

    public async Task<AccountDto> ArchiveAsync(int id, bool adjustToZero, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await LockToManageAsync(id, ct);
        if (account.IsArchived) return await ToDtoAsync(account, ct);

        var balance = BalanceOf(account, await ledger.MovementsAsync(ReportScope.Household, null, ct), null);
        if (balance != 0)
        {
            if (!adjustToZero)
                throw new AppValidationException("balance", "This account still has a balance. Move the money first, or archive it with a correction to zero.");
            var today = (await household.GetAsync(ct)).Today;
            db.Transactions.Add(new Transaction
            {
                Type = TransactionType.Adjustment,
                AdjustmentDirection = balance > 0 ? AdjustmentDirection.Decrease : AdjustmentDirection.Increase,
                Amount = Math.Abs(balance),
                AccountId = id,
                Date = today > account.OpeningDate ? today : account.OpeningDate,
                Note = "Balance set to zero when the account was archived",
            });
        }
        account.IsArchived = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ToDtoAsync(account, ct);
    }

    public async Task<AccountDto> UnarchiveAsync(int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await LockToManageAsync(id, ct);
        // An active account may have taken the name. Only the same kind counts: a Shared and a Private one may share a name.
        await CheckNameAsync(account.Name, account.OwnerUserId, id, ct, account.Visibility);
        account.IsArchived = false;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ToDtoAsync(account, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await LockToManageAsync(id, ct);
        if (await EntriesIncludingDeleted(id).AnyAsync(ct))
            throw new ConflictException("This account has entries, so it can't be deleted. Archive it instead.");
        db.Accounts.Remove(account); // soft delete (AppDbContext)
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    // ---- Rules --------------------------------------------------------------------------------------------------

    private async Task ChangeVisibilityAsync(Account account, SaveAccountRequest request, CancellationToken ct)
    {
        var me = current.RequireUserId();
        if (account.OwnerUserId != me)
            throw new ForbiddenException("Only the person who owns this account can change who sees it.");

        var live = EntriesIncludingDeleted(account.Id).Where(t => !t.IsDeleted);
        if (request.Visibility == Visibility.Private)
        {
            if (await live.AnyAsync(t => t.CreatedByUserId != me, ct))
                throw new AppValidationException("visibility", "Other family members have recorded entries here, so it has to stay shared.");
        }
        else if (!request.ConfirmShare && await live.CountAsync(ct) is > 0 and var count)
        {
            throw new AppValidationException("confirmShare",
                $"The whole family will see this account's balance and {(count == 1 ? "its 1 past entry" : $"all {count} past entries")}, notes included.");
        }
        account.Visibility = request.Visibility;
    }

    /// <param name="within">Look only at accounts of this visibility; null = at all of them.</param>
    private async Task CheckNameAsync(string name, string ownerUserId, int? exceptId, CancellationToken ct, Visibility? within = null)
    {
        var trimmed = name.Trim();
        if (await db.Accounts.AnyAsync(a => a.Name == trimmed && a.OwnerUserId == ownerUserId && !a.IsArchived && a.Id != exceptId
                && (within == null || a.Visibility == within), ct))
            throw new AppValidationException("name", "There is already an account with this name.");
    }

    private async Task CheckOpeningDateAsync(DateOnly date, int? accountId, CancellationToken ct)
    {
        if (date > (await household.GetAsync(ct)).Today)
            throw new AppValidationException("openingDate", "The opening date can't be in the future.");
        if (accountId is not { } id) return;
        var first = await EntriesIncludingDeleted(id).Where(t => !t.IsDeleted).MinAsync(t => (DateOnly?)t.Date, ct);
        if (first < date)
            throw new AppValidationException("openingDate", $"This account has an entry on {first:d MMM yyyy}. The opening date can't be after it.");
    }

    private static void Apply(Account account, SaveAccountRequest r)
    {
        account.Name = r.Name.Trim();
        account.Type = r.Type;
        account.Institution = string.IsNullOrWhiteSpace(r.Institution) ? null : r.Institution.Trim();
        account.Currency = r.Currency;
        account.OpeningBalance = Money.Round(r.OpeningBalance);
        account.OpeningDate = r.OpeningDate;
        account.IncludeInNetWorth = r.IncludeInNetWorth;
    }

    /// <summary>Every entry touching the account, including deleted ones (they can be restored). Household stated explicitly: no filter here.</summary>
    private IQueryable<Transaction> EntriesIncludingDeleted(int accountId)
    {
        var hid = current.RequireHouseholdId();
        return db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.HouseholdId == hid && (t.AccountId == accountId || t.ToAccountId == accountId));
    }

    private async Task<Account> FindAsync(int id, CancellationToken ct) =>
        await db.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Account not found.");

    /// <summary>Locks the account first, so no entry can be added or changed in it until this change is saved.</summary>
    private async Task<Account> LockToManageAsync(int id, CancellationToken ct)
    {
        await db.Accounts.LockAsync([id], ct);
        var account = await FindAsync(id, ct);
        return CanManage(account) ? account
            : throw new ForbiddenException("Only the person who owns this account, or the household owner, can change it.");
    }

    private bool CanManage(Account a) => a.OwnerUserId == current.UserId || current.Role == MemberRole.Owner;

    private static decimal BalanceOf(Account a, IReadOnlyDictionary<int, decimal> movements, DateOnly? asOf) =>
        (asOf is null || a.OpeningDate <= asOf ? a.OpeningBalance : 0) + movements.GetValueOrDefault(a.Id);

    private async Task<AccountDto> ToDtoAsync(Account account, CancellationToken ct) => (await ToDtosAsync([account], ct))[0];

    private async Task<IReadOnlyList<AccountDto>> ToDtosAsync(IReadOnlyList<Account> accounts, CancellationToken ct)
    {
        var movements = await ledger.MovementsAsync(ReportScope.Household, null, ct);
        var names = await db.HouseholdMembers.AsNoTracking().ToDictionaryAsync(m => m.UserId, m => m.DisplayName, ct);
        return accounts.Select(a => new AccountDto(
            a.Id, a.Name, a.Type, a.Institution, a.Currency, a.OpeningBalance, a.OpeningDate, a.IncludeInNetWorth, a.IsArchived,
            a.Visibility, names.GetValueOrDefault(a.OwnerUserId, ""), a.OwnerUserId == current.UserId, CanManage(a),
            BalanceOf(a, movements, null))).ToList();
    }
}
