using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Household;

namespace TTrack.API.Modules.Transactions.Services;

/// <summary>
/// Renaming and deleting a tag everywhere (docs/modules/CATEGORIES.md). "Everywhere" means the entries the caller sees
/// in full, the ones they could change one by one: a tag on somebody else's private money stays as it is.
/// </summary>
public sealed class TagService(AppDbContext db, ICurrentMember current, Platform.Time.IClock clock) : ITagService
{
    public Task RenameAsync(string name, string newName, CancellationToken ct) =>
        ReplaceAsync(name, TransactionTag.Clean([newName]).Single(), ct);

    public Task DeleteAsync(string name, CancellationToken ct) => ReplaceAsync(name, null, ct);

    private async Task ReplaceAsync(string name, string? newName, CancellationToken ct)
    {
        var upper = name.Trim().TrimStart('#').ToUpper();
        var household = current.RequireHouseholdId();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Saving an entry locks its accounts too, so it and this take turns.
        var accounts = await db.Accounts.Select(a => a.Id).ToListAsync(ct);
        await db.Accounts.LockAsync(accounts.Select(id => (int?)id), ct);

        // Deleted entries as well, so restoring one doesn't bring the old name back. That needs the filters off, which
        // would also uncover other people's accounts: hence the ids read above, and the household stated here.
        var entries = await db.Transactions.IgnoreQueryFilters()
            .Where(t => t.HouseholdId == household
                && accounts.Contains(t.AccountId) && (t.ToAccountId == null || accounts.Contains(t.ToAccountId.Value))
                && db.TransactionTags.Any(x => x.TransactionId == t.Id && x.Name.ToUpper() == upper))
            .Select(t => t.Id).ToListAsync(ct);
        if (entries.Count == 0) return;

        var tags = await db.TransactionTags.Where(x => entries.Contains(x.TransactionId)).ToListAsync(ct);
        var old = tags.Where(x => x.Name.ToUpper() == upper).ToList();
        db.TransactionTags.RemoveRange(old);
        await db.SaveChangesAsync(ct); // first: "work" to "Work" must not meet itself

        if (newName is not null)
        {
            // An entry that already carries the new name keeps that one.
            var has = tags.Except(old).Where(x => string.Equals(x.Name, newName, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.TransactionId).ToHashSet();
            db.TransactionTags.AddRange(old.Select(x => x.TransactionId).Distinct().Where(id => !has.Contains(id))
                .Select(id => new TransactionTag { TransactionId = id, Name = newName }));
        }

        var now = clock.UtcNow;
        await db.Transactions.IgnoreQueryFilters().Where(t => t.HouseholdId == household && entries.Contains(t.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UpdatedAt, now), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
