using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;

namespace TTrack.API.Modules.Transactions.Services;

public sealed class TransactionMapper(AppDbContext db) : ITransactionMapper
{
    public async Task<IReadOnlyList<TransactionDto>> ToDtosAsync(IReadOnlyCollection<Transaction> entries, CancellationToken ct)
    {
        if (entries.Count == 0) return [];

        // db.Accounts is filtered, so an account missing here is one the caller may not see.
        var accounts = await db.Accounts.AsNoTracking()
            .Select(a => new { a.Id, a.Name, a.Currency, a.IsArchived }).ToDictionaryAsync(a => a.Id, ct);
        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var members = await db.HouseholdMembers.AsNoTracking().ToDictionaryAsync(m => m.UserId, m => m.DisplayName, ct);
        var transferIds = entries.Where(t => t.Type == TransactionType.Transfer).Select(t => t.Id).ToList();
        var fees = transferIds.Count == 0 ? [] : await db.Transactions.AsNoTracking()
            .Where(f => f.FeeForTransactionId != null && transferIds.Contains(f.FeeForTransactionId.Value))
            .ToDictionaryAsync(f => f.FeeForTransactionId!.Value, f => f.Amount, ct);

        var ids = entries.Select(t => t.Id).ToList();
        var tags = (await db.TransactionTags.AsNoTracking().Where(x => ids.Contains(x.TransactionId)).ToListAsync(ct))
            .ToLookup(x => x.TransactionId, x => x.Name);

        return entries.Where(IsVisible).Select(t =>
        {
            var from = accounts.GetValueOrDefault(t.AccountId);
            var to = t.ToAccountId is { } toId ? accounts.GetValueOrDefault(toId) : null;
            var hidden = from is null || (t.ToAccountId is not null && to is null);

            // Seen from the visible side only. If "from" is hidden, show what ARRIVED — the amount that left, and its
            // currency, belong to the private account.
            var amount = from is null ? t.ToAmount ?? t.Amount : t.Amount;
            var currency = (from ?? to)!.Currency;

            return new TransactionDto(
                t.Id, t.Type, t.Date, amount, currency,
                from?.Id, from?.Name, to?.Id, to?.Name,
                hidden ? null : t.ToAmount, hidden || t.ToAmount is null ? null : to!.Currency,
                t.CategoryId, t.CategoryId is { } c ? categories.GetValueOrDefault(c) : null,
                t.Payee, hidden ? null : t.Note, t.AdjustmentDirection,
                fees.TryGetValue(t.Id, out var fee) ? fee : null, // filtered too: visible only when the account that paid it is
                t.FeeForTransactionId,
                members.GetValueOrDefault(t.CreatedByUserId, ""),
                hidden,
                CanEdit: !hidden && t.FeeForTransactionId is null && !from!.IsArchived && to?.IsArchived != true,
                Tags: hidden ? [] : tags[t.Id].Order().ToList()); // free text, withheld like the note (D9)
        }).ToList();

        // An account can turn private between the caller's query and this one. Then the entry isn't theirs to see.
        bool IsVisible(Transaction t) => accounts.ContainsKey(t.AccountId) || (t.ToAccountId is { } to && accounts.ContainsKey(to));
    }
}
