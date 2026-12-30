using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Accounts.Entities;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Modules.Categories.Services;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Transactions.Services;

/// <summary>Recording money (docs/modules/TRANSACTIONS.md). D-numbers below refer to that file.</summary>
public sealed class TransactionService(
    AppDbContext db,
    ITransactionMapper mapper,
    ICategoryService categories,
    ICurrentMember current,
    IHouseholdInfo household) : ITransactionService
{
    public async Task<TransactionListDto> ListAsync(TransactionFilter f, CancellationToken ct)
    {
        var query = db.Transactions.AsNoTracking();
        if (f.From is { } from) query = query.Where(t => t.Date >= from);
        if (f.To is { } to) query = query.Where(t => t.Date <= to);
        if (f.Type is { } type) query = query.Where(t => t.Type == type);
        if (f.Scope == ReportScope.Me)
        {
            var me = current.RequireUserId();
            query = query.Where(t => db.Accounts.Any(a => a.OwnerUserId == me && (a.Id == t.AccountId || a.Id == t.ToAccountId)));
        }
        if (f.NetWorthOnly)
            query = query.Where(t => db.Accounts.Any(a => a.IncludeInNetWorth && (a.Id == t.AccountId || a.Id == t.ToAccountId)));
        if (f.AccountId is { } accountId)
        {
            // 404 for an account you can't see: otherwise its id could be guessed from which transfers match (D9).
            if (!await db.Accounts.AnyAsync(a => a.Id == accountId, ct)) throw new NotFoundException("Account not found.");
            query = query.Where(t => t.AccountId == accountId || t.ToAccountId == accountId);
        }
        if (f.CategoryId is { } categoryId)
        {
            // A parent category includes its children.
            query = query.Where(t => t.CategoryId == categoryId
                || db.Categories.Any(c => c.Id == t.CategoryId && c.ParentId == categoryId));
        }
        if (!string.IsNullOrWhiteSpace(f.Tag))
        {
            var tag = f.Tag.Trim().TrimStart('#').ToUpper();
            query = FullyVisible(query).Where(t => db.TransactionTags.Any(x => x.TransactionId == t.Id && x.Name.ToUpper() == tag));
        }
        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            // Only entries whose text the caller may read: matching a hidden note would reveal it word by word (D9).
            var q = f.Q.Trim();
            var upper = q.ToUpper(); // names compare byte for byte in the database, so case is folded here
            var tagText = upper.StartsWith('#') && upper.Length > 1 ? upper[1..] : upper; // shown as #tag, stored without
            query = FullyVisible(query).Where(t => t.Note!.Contains(q) || t.Payee!.Contains(q)
                || db.Categories.Any(c => c.Id == t.CategoryId && c.Name.ToUpper().Contains(upper))
                || db.TransactionTags.Any(x => x.TransactionId == t.Id && x.Name.ToUpper().Contains(tagText)));
        }

        var home = (await household.GetAsync(ct)).HomeCurrency;
        var sums = await query
            .Where(t => t.Type == TransactionType.Income || t.Type == TransactionType.Expense)
            .Where(t => db.Accounts.Any(a => a.Id == t.AccountId && a.Currency == home))
            .GroupBy(t => t.Type)
            .Select(g => new { g.Key, Total = g.Sum(t => t.Amount) })
            .ToDictionaryAsync(g => g.Key, g => g.Total, ct);

        var (page, pageSize) = Paging.Clamp(f.Page, f.PageSize);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(t => t.Date).ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new TransactionListDto(
            await mapper.ToDtosAsync(rows, ct), total,
            sums.GetValueOrDefault(TransactionType.Income), sums.GetValueOrDefault(TransactionType.Expense), home);
    }

    public async Task<TransactionDto> GetAsync(int id, CancellationToken ct) => await ToDtoAsync(await FindAsync(id, ct), ct);

    public async Task<IReadOnlyList<PayeeSuggestionDto>> PayeesAsync(string? q, CancellationToken ct)
    {
        // From visible entries only (D6). Payees exist on income/expense alone, whose single account is visible here.
        var query = db.Transactions.AsNoTracking().Where(t => t.Payee != null);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(t => t.Payee!.Contains(q.Trim()));
        var latest = await query.GroupBy(t => t.Payee).Select(g => g.Max(t => t.Id))
            .OrderByDescending(id => id).Take(10).ToListAsync(ct);
        var rows = await db.Transactions.AsNoTracking().Where(t => latest.Contains(t.Id)).OrderByDescending(t => t.Id).ToListAsync(ct);
        return rows.Select(t => new PayeeSuggestionDto(t.Payee!, t.Type, t.CategoryId)).ToList();
    }

    public async Task<IReadOnlyList<string>> TagsAsync(string? q, CancellationToken ct)
    {
        var mine = FullyVisible(db.Transactions);
        var query = db.TransactionTags.Where(x => mine.Any(t => t.Id == x.TransactionId));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var text = q.Trim().TrimStart('#').ToUpper();
            query = query.Where(x => x.Name.ToUpper().Contains(text));
        }
        // "Work" and "work" are one tag to people: offer one spelling of it.
        return await query.GroupBy(x => x.Name.ToUpper()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => g.Min(x => x.Name)!).Take(50).ToListAsync(ct);
    }

    /// <summary>Entries whose every account the caller sees: the only ones whose free text they may read (D9).</summary>
    private IQueryable<Transaction> FullyVisible(IQueryable<Transaction> query) => query.Where(t =>
        db.Accounts.Any(a => a.Id == t.AccountId) && (t.ToAccountId == null || db.Accounts.Any(a => a.Id == t.ToAccountId)));

    public async Task<TransactionDto> CreateAsync(SaveTransactionRequest request, CancellationToken ct)
    {
        if (await FindByRequestIdAsync(request.ClientRequestId, ct) is { } already) return await ToDtoAsync(already, ct);

        // Before any change or transaction: an older household may still need its categories created.
        if (request.FeeAmount > 0) await categories.GetBankFeesAsync(ct);
        var entry = new Transaction { ClientRequestId = request.ClientRequestId };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Accounts.LockAsync([request.AccountId, request.ToAccountId], ct);
        // Again, now that nobody else can be saving it: the first attempt may have finished while we waited, and the
        // account may have changed since, so checking the rules first could refuse a repeat of something already saved.
        if (await FindByRequestIdAsync(request.ClientRequestId, ct) is { } saved) return await ToDtoAsync(saved, ct);
        await ApplyAsync(entry, request, isNew: true, ct);
        try
        {
            db.Transactions.Add(entry);
            await db.SaveChangesAsync(ct); // the fee row needs this id
            await SyncFeeAsync(entry, request, ct);
            await SyncTagsAsync(entry, request, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException) when (request.ClientRequestId is not null)
        {
            // The same request arrived twice at once and the other one won (unique index). Answer with its entry.
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (await FindByRequestIdAsync(request.ClientRequestId, ct) is not { } winner) throw;
            return await ToDtoAsync(winner, ct);
        }
        return await ToDtoAsync(entry, ct);
    }

    public async Task<TransactionDto> UpdateAsync(int id, SaveTransactionRequest request, CancellationToken ct)
    {
        // Before any change or transaction: an older household may still need its categories created.
        if (request.FeeAmount > 0) await categories.GetBankFeesAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await LockForChangeAsync(db.Transactions, id, request, ct);
        await RequireCanChangeAsync(entry, ct);
        await ApplyAsync(entry, request, isNew: false, ct);
        await SyncFeeAsync(entry, request, ct);
        await SyncTagsAsync(entry, request, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ToDtoAsync(entry, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await LockForChangeAsync(db.Transactions, id, null, ct);
        await RequireCanChangeAsync(entry, ct);
        db.Transactions.Remove(entry); // soft delete (AppDbContext)
        if (await FindFeeAsync(id, ct) is { } fee) db.Transactions.Remove(fee);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<TransactionDto> RestoreAsync(int id, CancellationToken ct)
    {
        var hid = current.RequireHouseholdId();
        var deleted = db.Transactions.IgnoreQueryFilters().Where(t => t.HouseholdId == hid && t.IsDeleted);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await LockForChangeAsync(deleted, id, null, ct);
        var fees = await deleted.Where(t => t.FeeForTransactionId == id).ToListAsync(ct);

        // The filter was off, so visibility is checked here. No visible account at all = it doesn't exist for the caller.
        var visible = await VisibleAccountsAsync(entry, ct);
        if (visible.Count == 0) throw new NotFoundException("Entry not found.");
        await RequireCanChangeAsync(entry, ct);
        if (visible.Any(a => entry.Date < a.OpeningDate))
            throw new ConflictException("The account's opening date has moved past this entry, so it can't be restored.");

        foreach (var row in fees.Prepend(entry)) row.IsDeleted = false;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await ToDtoAsync(entry, ct);
    }

    // ---- Rules --------------------------------------------------------------------------------------------------

    /// <summary>
    /// Locks every account this change touches (where the entry is now and where it is going), then loads the entry.
    /// Two people changing the same entry therefore take turns, because both need its accounts.
    /// </summary>
    private async Task<Transaction> LockForChangeAsync(IQueryable<Transaction> source, int id, SaveTransactionRequest? change, CancellationToken ct)
    {
        var before = await source.AsNoTracking().Where(t => t.Id == id).Select(t => new { t.AccountId, t.ToAccountId }).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Entry not found.");
        await db.Accounts.LockAsync([before.AccountId, before.ToAccountId, change?.AccountId, change?.ToAccountId], ct);

        var entry = await source.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Entry not found.");
        return entry.AccountId == before.AccountId && entry.ToAccountId == before.ToAccountId ? entry
            : throw new ConflictException("Someone changed this entry a moment ago. Open it again and retry.");
    }

    /// <summary>Validates against the database and copies the request onto the entry, clearing what the type doesn't use.</summary>
    private async Task ApplyAsync(Transaction entry, SaveTransactionRequest r, bool isNew, CancellationToken ct)
    {
        var isTransfer = r.Type == TransactionType.Transfer;
        var isIncomeOrExpense = r.Type is TransactionType.Income or TransactionType.Expense;

        var from = await UsableAccountAsync(r.AccountId, "accountId", ct);
        var to = isTransfer ? await UsableAccountAsync(r.ToAccountId!.Value, "toAccountId", ct) : null;

        // D4. One day of slack because "today" differs between a travelling phone and the household's time zone.
        var today = (await household.GetAsync(ct)).Today;
        if (r.Date > today.AddDays(1))
            throw new AppValidationException("date", "The date can't be in the future.");
        foreach (var account in new[] { from, to })
            if (account is not null && r.Date < account.OpeningDate)
                throw new AppValidationException("date", $"{account.Name} starts on {account.OpeningDate:d MMM yyyy}. Pick that day or later.");

        decimal? toAmount = null;
        if (to is not null && to.Currency != from.Currency)
            toAmount = Money.Round(r.ToAmount ?? throw new AppValidationException("toAmount", $"Enter how much {to.Currency} arrived."));

        if (isIncomeOrExpense) await CheckCategoryAsync(entry, r, isNew, ct);

        entry.Type = r.Type;
        entry.Date = r.Date;
        entry.Amount = Money.Round(r.Amount);
        entry.AccountId = from.Id;
        entry.ToAccountId = to?.Id;
        entry.ToAmount = toAmount;
        entry.CategoryId = isIncomeOrExpense ? r.CategoryId : null;
        entry.Payee = isIncomeOrExpense ? Clean(r.Payee) : null;
        entry.Note = Clean(r.Note);
        entry.AdjustmentDirection = r.Type == TransactionType.Adjustment ? r.AdjustmentDirection : null;
    }

    private async Task<Account> UsableAccountAsync(int id, string field, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Account not found.");
        return account.IsArchived
            ? throw new AppValidationException(field, $"{account.Name} is archived. Unarchive it first.")
            : account;
    }

    private async Task CheckCategoryAsync(Transaction entry, SaveTransactionRequest r, bool isNew, CancellationToken ct)
    {
        var category = await db.Categories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == r.CategoryId, ct)
            ?? throw new NotFoundException("Category not found.");
        var wanted = r.Type == TransactionType.Income ? CategoryKind.Income : CategoryKind.Expense;
        if (category.Kind != wanted)
            throw new AppValidationException("categoryId", $"{category.Name} is an {category.Kind.ToString().ToLowerInvariant()} category.");
        if (category.IsArchived && (isNew || entry.CategoryId != category.Id))
            throw new AppValidationException("categoryId", $"{category.Name} is archived.");
    }

    /// <summary>D11: create, update or remove the transfer's fee row so it matches the request.</summary>
    private async Task SyncFeeAsync(Transaction entry, SaveTransactionRequest r, CancellationToken ct)
    {
        var amount = r.Type == TransactionType.Transfer ? Money.Round(r.FeeAmount ?? 0) : 0;
        var fee = await FindFeeAsync(entry.Id, ct);
        if (amount == 0)
        {
            if (fee is null) return;
            fee.FeeForTransactionId = null; // unlink, so restoring the transfer later doesn't bring back a removed fee
            fee.IsDeleted = true;
            return;
        }
        if (fee is null)
        {
            fee = new Transaction { FeeForTransactionId = entry.Id, CategoryId = (await categories.GetBankFeesAsync(ct)).Id };
            db.Transactions.Add(fee);
        }
        fee.Type = TransactionType.Expense;
        fee.Date = entry.Date;
        fee.Amount = amount;
        fee.AccountId = entry.AccountId;
    }

    private async Task SyncTagsAsync(Transaction entry, SaveTransactionRequest r, CancellationToken ct)
    {
        var wanted = TransactionTag.Clean(r.Tags);
        var existing = await db.TransactionTags.Where(x => x.TransactionId == entry.Id).ToListAsync(ct);
        // Exact spelling, so "work" can become "Work". Removals are saved first, so the two never meet.
        var gone = existing.Where(x => !wanted.Contains(x.Name, StringComparer.Ordinal)).ToList();
        if (gone.Count > 0)
        {
            db.TransactionTags.RemoveRange(gone);
            await db.SaveChangesAsync(ct);
        }
        db.TransactionTags.AddRange(wanted.Where(n => !existing.Any(x => x.Name == n))
            .Select(n => new TransactionTag { TransactionId = entry.Id, Name = n }));
    }

    /// <summary>D10 and ACCOUNTS D11: the caller sees every account the entry touches, none is archived, and it isn't a fee row.</summary>
    private async Task RequireCanChangeAsync(Transaction entry, CancellationToken ct)
    {
        var visible = await VisibleAccountsAsync(entry, ct);
        if (visible.Count < (entry.ToAccountId is null ? 1 : 2))
            throw new ForbiddenException("This moved money from or to someone's private account, so only they can change it.");
        if (visible.FirstOrDefault(a => a.IsArchived) is { } archived)
            throw new ConflictException($"{archived.Name} is archived. Unarchive it first.");
        if (entry.FeeForTransactionId is not null)
            throw new ConflictException("This is a transfer's fee. Change the transfer instead.");
    }

    private Task<List<Account>> VisibleAccountsAsync(Transaction entry, CancellationToken ct) =>
        db.Accounts.AsNoTracking().Where(a => a.Id == entry.AccountId || a.Id == entry.ToAccountId).ToListAsync(ct);

    private Task<Transaction?> FindFeeAsync(int transferId, CancellationToken ct) =>
        db.Transactions.SingleOrDefaultAsync(t => t.FeeForTransactionId == transferId, ct);

    private async Task<Transaction> FindAsync(int id, CancellationToken ct) =>
        await db.Transactions.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Entry not found.");

    /// <summary>Deleted entries count too: a retry must not bring back something the person already removed.</summary>
    private async Task<Transaction?> FindByRequestIdAsync(Guid? requestId, CancellationToken ct)
    {
        if (requestId is null) return null;
        var (hid, me) = (current.RequireHouseholdId(), current.RequireUserId());
        var entry = await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(t => t.HouseholdId == hid && t.CreatedByUserId == me && t.ClientRequestId == requestId, ct);
        // The caller recorded it, but may have lost sight of its accounts since (made private by their owner).
        return entry is null || (await VisibleAccountsAsync(entry, ct)).Count > 0 ? entry : throw new NotFoundException("Entry not found.");
    }

    private async Task<TransactionDto> ToDtoAsync(Transaction entry, CancellationToken ct) =>
        (await mapper.ToDtosAsync([entry], ct)).SingleOrDefault() ?? throw new NotFoundException("Entry not found.");

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
