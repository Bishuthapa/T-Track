using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Budgets.Entities;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Platform.Time;

namespace TTrack.API.Modules.Categories.Services;

public sealed class CategoryService(AppDbContext db, ICurrentMember current, IClock clock) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct)
    {
        await EnsureSeededAsync(ct);
        var all = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        var counts = await db.Transactions.Where(t => t.CategoryId != null).GroupBy(t => t.CategoryId!.Value)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var children = all.Where(c => c.ParentId is not null).ToLookup(c => c.ParentId);
        return all.Where(c => c.ParentId is null)
            .SelectMany(p => children[p.Id].Prepend(p))
            .Select(c => ToDto(c, counts.GetValueOrDefault(c.Id)))
            .ToList();
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken ct)
    {
        await EnsureSeededAsync(ct);
        var name = request.Name.Trim();
        if (request.ParentId is { } parentId && (await RequireParentAsync(parentId, request.Kind, ct)) is { IsArchived: true } hidden)
            throw new AppValidationException("parentId", $"{hidden.Name} is archived.");
        await CheckNameAsync(name, request.Kind, request.ParentId, null, ct);
        var last = await db.Categories.Where(c => c.Kind == request.Kind && c.ParentId == request.ParentId)
            .MaxAsync(c => (int?)c.SortOrder, ct);
        var category = new Category
        {
            Name = name, Kind = request.Kind, ParentId = request.ParentId, SortOrder = (last ?? -1) + 1,
            Color = request.Color, Icon = request.Icon,
        };
        db.Categories.Add(category);
        await SaveNameAsync(ct);
        return ToDto(category, 0);
    }

    public async Task<CategoryDto> UpdateAsync(int id, UpdateCategoryRequest request, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        var name = request.Name.Trim();
        if (request.ParentId != category.ParentId && request.ParentId is { } parentId)
        {
            if (parentId == id) throw new AppValidationException("parentId", "A category can't be inside itself.");
            if (await db.Categories.AnyAsync(c => c.ParentId == id, ct))
                throw new AppValidationException("parentId", "It has subcategories of its own, so it has to stay at the top.");
            var parent = await RequireParentAsync(parentId, category.Kind, ct);
            if (parent.IsArchived && !category.IsArchived)
                throw new AppValidationException("parentId", $"{parent.Name} is archived.");
        }
        await CheckNameAsync(name, category.Kind, request.ParentId, id, ct);
        if (category.ParentId != request.ParentId) // moved: it joins the end of its new neighbours
            category.SortOrder = 1 + (await db.Categories.Where(c => c.Kind == category.Kind && c.ParentId == request.ParentId)
                .MaxAsync(c => (int?)c.SortOrder, ct) ?? -1);
        category.Name = name;
        category.ParentId = request.ParentId;
        category.Color = request.Color;
        category.Icon = request.Icon;
        await SaveNameAsync(ct);
        return ToDto(category, await db.Transactions.CountAsync(t => t.CategoryId == id, ct));
    }

    public async Task MoveAsync(int id, bool up, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        var siblings = await db.Categories.Where(c => c.Kind == category.Kind && c.ParentId == category.ParentId)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        var at = siblings.FindIndex(c => c.Id == id);
        // Past the archived ones: they are out of sight, so swapping with one would look like nothing happened.
        var other = up ? siblings.Take(at).LastOrDefault(c => !c.IsArchived) : siblings.Skip(at + 1).FirstOrDefault(c => !c.IsArchived);
        if (other is null) return;
        var to = siblings.IndexOf(other);
        (siblings[at], siblings[to]) = (other, siblings[at]);
        for (var i = 0; i < siblings.Count; i++) siblings[i].SortOrder = i;
        await db.SaveChangesAsync(ct);
    }

    public async Task ArchiveAsync(int id, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        var rows = await db.Categories.Where(c => c.ParentId == id).ToListAsync(ct);
        rows.Add(category);
        RequireUnprotected(rows);
        rows.ForEach(c => c.IsArchived = true);
        await db.SaveChangesAsync(ct);
    }

    public async Task UnarchiveAsync(int id, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        category.IsArchived = false;
        if (category.ParentId is { } parentId) (await FindAsync(parentId, ct)).IsArchived = false;
        await db.SaveChangesAsync(ct);
    }

    public async Task MergeAsync(int id, int targetId, CancellationToken ct)
    {
        var userId = current.RequireUserId();
        if (!await db.HouseholdMembers.AnyAsync(m => m.UserId == userId && m.IsActive && m.Role == MemberRole.Owner, ct))
            throw new ForbiddenException("Only the household owner can merge categories.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var source = await FindAsync(id, ct);
        var target = await FindAsync(targetId, ct);
        if (id == targetId) throw new AppValidationException("targetId", "Pick a different category.");
        if (source.Kind != target.Kind) throw new AppValidationException("targetId", "Income and expense categories can't be merged.");
        if (target.IsArchived) throw new AppValidationException("targetId", $"{target.Name} is archived.");
        RequireUnprotected([source]);
        if (await db.Categories.AnyAsync(c => c.ParentId == id && !c.IsArchived, ct))
            throw new ConflictException($"Move or merge the subcategories of {source.Name} first.");

        // Every member's entries, private and deleted ones too: the category is the household's, and a restored entry
        // must not come back under a merged-away name. Household stated explicitly: no query filters here.
        var householdId = current.RequireHouseholdId();
        var now = clock.UtcNow;
        // Its subcategories are all archived by now; their entries would otherwise stay listed under the old name.
        var moving = await db.Categories.Where(c => c.ParentId == id && c.Id != targetId).Select(c => c.Id).ToListAsync(ct);
        moving.Add(id);
        await db.Transactions.IgnoreQueryFilters()
            .Where(t => t.HouseholdId == householdId && t.CategoryId != null && moving.Contains(t.CategoryId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.CategoryId, targetId).SetProperty(t => t.UpdatedAt, now), ct);
        // Budget lines follow their entries. Every budget, private ones too; where both had a line, the limits add up.
        var budgets = await db.Budgets.IgnoreQueryFilters().Include(b => b.Lines)
            .Where(b => b.HouseholdId == householdId && !b.IsDeleted && b.Lines.Any(l => moving.Contains(l.CategoryId)))
            .ToListAsync(ct);
        var parentOf = await db.Categories.IgnoreQueryFilters().Where(c => c.HouseholdId == householdId)
            .ToDictionaryAsync(c => c.Id, c => c.ParentId, ct);
        foreach (var budget in budgets)
        {
            var old = budget.Lines.Where(l => moving.Contains(l.CategoryId)).ToList();
            var into = budget.Lines.FirstOrDefault(l => l.CategoryId == targetId);
            if (into is null)
                budget.Lines.Add(into = new BudgetLine { CategoryId = targetId, Rollover = old.Any(l => l.Rollover) });
            into.Limit += old.Sum(l => l.Limit);
            old.ForEach(l => budget.Lines.Remove(l));
            BudgetLine.FoldIntoParents(budget.Lines, parentOf);
            db.Entry(budget).Property(b => b.UpdatedAt).IsModified = true;
        }
        source.IsArchived = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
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

    private static CategoryDto ToDto(Category c, int entries) =>
        new(c.Id, c.Name, c.Kind, c.ParentId, c.IsArchived, c.SystemKey is not null, entries, c.Color, c.Icon);

    private async Task<Category> FindAsync(int id, CancellationToken ct) =>
        await db.Categories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Category not found.");

    /// <summary>Two levels only (CATEGORIES D1): a parent is a top-level category of the same kind.</summary>
    private async Task<Category> RequireParentAsync(int parentId, CategoryKind kind, CancellationToken ct)
    {
        var parent = await FindAsync(parentId, ct);
        if (parent.ParentId is not null) throw new AppValidationException("parentId", "Subcategories can't have their own subcategories.");
        if (parent.Kind != kind) throw new AppValidationException("parentId", $"{parent.Name} is not an {kind.ToString().ToLowerInvariant()} category.");
        return parent;
    }

    private const string NameTaken = "There is already a category with this name here (it may be archived).";

    private async Task CheckNameAsync(string name, CategoryKind kind, int? parentId, int? exceptId, CancellationToken ct)
    {
        var upper = name.ToUpper();
        if (await db.Categories.AnyAsync(c => c.Kind == kind && c.ParentId == parentId && c.Name.ToUpper() == upper && c.Id != exceptId, ct))
            throw new AppValidationException("name", NameTaken);
    }

    /// <summary>Two people adding the same name at once both pass the check; the unique index stops the second.</summary>
    private async Task SaveNameAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new AppValidationException("name", NameTaken);
        }
    }

    private static void RequireUnprotected(IEnumerable<Category> rows)
    {
        if (rows.FirstOrDefault(c => c.SystemKey is not null) is { } kept)
            throw new ConflictException($"{kept.Name} is used for transfer fees, so it has to stay. You can rename it.");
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
