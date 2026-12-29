using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Household;

namespace TTrack.API.Modules.Categories.Services;

public sealed class CategoryService(AppDbContext db, ICurrentMember current) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct)
    {
        await EnsureSeededAsync(ct);
        var all = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        var children = all.Where(c => c.ParentId is not null).ToLookup(c => c.ParentId);
        return all.Where(c => c.ParentId is null)
            .SelectMany(p => children[p.Id].Prepend(p))
            .Select(c => new CategoryDto(c.Id, c.Name, c.Kind, c.ParentId, c.IsArchived))
            .ToList();
    }

    public async Task<Category> GetBankFeesAsync(CancellationToken ct)
    {
        await EnsureSeededAsync(ct);
        return await db.Categories.SingleAsync(c => c.SystemKey == Category.BankFeesKey, ct);
    }

    public async Task SeedAsync(int householdId, string createdByUserId, CancellationToken ct)
    {
        Category Make(CategorySeed.Parent p, string name, int order, int? parentId) => new()
        {
            HouseholdId = householdId,
            CreatedByUserId = createdByUserId,
            Name = name,
            Kind = p.Kind,
            ParentId = parentId,
            SortOrder = order,
            IsSystem = true,
            SystemKey = name == CategorySeed.BankFeesName ? Category.BankFeesKey : null,
        };

        var parents = CategorySeed.All.Select((p, i) => (Seed: p, Row: Make(p, p.Name, i, null))).ToList();
        db.Categories.AddRange(parents.Select(p => p.Row));
        await db.SaveChangesAsync(ct); // parents first: children need their ids

        db.Categories.AddRange(parents.SelectMany(p => p.Seed.Children.Select((name, i) => Make(p.Seed, name, i, p.Row.Id))));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Households created before Phase 1 have no categories yet: give them the list the first time it's needed.</summary>
    private async Task EnsureSeededAsync(CancellationToken ct)
    {
        if (await db.Categories.AnyAsync(ct)) return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await SeedAsync(current.RequireHouseholdId(), current.RequireUserId(), ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two people opened the app at once and the other request seeded first (unique name index). Use theirs.
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            if (!await db.Categories.AnyAsync(ct)) throw;
        }
    }
}
