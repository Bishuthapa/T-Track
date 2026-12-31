using Microsoft.EntityFrameworkCore;
using TTrack.API.Modules.Budgets.Dtos;
using TTrack.API.Modules.Budgets.Entities;
using TTrack.API.Modules.Budgets.Queries;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Modules.Reports.Dtos;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Budgets.Services;

public sealed class BudgetService(AppDbContext db, ICurrentMember current, IHouseholdInfo household, IBudgetQueries spending) : IBudgetService
{
    /// <summary>How far back a rolled-over amount is followed.</summary>
    private const int MaxRolloverMonths = 24;

    private sealed record Calendar(BudgetMonthMode Mode, int? StartDay, string Currency)
    {
        public BudgetPeriod Containing(DateOnly date) => BudgetPeriod.Containing(date, Mode, StartDay);
        public BudgetPeriod Before(BudgetPeriod period) => period.Previous(Mode, StartDay);
    }

    public async Task<BudgetDto> GetAsync(DateOnly date, BudgetScope scope, CancellationToken ct)
    {
        var calendar = await CalendarAsync(ct);
        var period = calendar.Containing(date);
        var budget = await FindAsync(period, scope, ct);

        // The months before, newest first, only as far as some line still carries from them.
        var earlier = new List<(BudgetPeriod Period, Budget Budget)>();
        var carrying = budget?.Lines.Where(l => l.Rollover).Select(l => l.CategoryId).ToHashSet() ?? [];
        var month = period;
        while (carrying.Count > 0 && earlier.Count < MaxRolloverMonths)
        {
            month = calendar.Before(month);
            if (await FindAsync(month, scope, ct) is not { } before) break;
            earlier.Add((month, before));
            carrying.IntersectWith(before.Lines.Where(l => l.Rollover).Select(l => l.CategoryId));
        }

        var rows = await spending.SpendingAsync(earlier.Count > 0 ? earlier[^1].Period.From : period.From, period.To, scope, calendar.Currency, ct);
        var parents = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.ParentId, ct);

        var spent = SpentByLine(rows, period, budget, parents, out var unbudgeted);
        var history = earlier.Select(e => (e.Budget, Spent: SpentByLine(rows, e.Period, e.Budget, parents, out _))).ToList();

        var lines = (budget?.Lines ?? []).Select(line =>
        {
            var carried = line.Rollover ? Carried(line.CategoryId, history) : 0;
            var used = spent.GetValueOrDefault(line.CategoryId);
            return new BudgetLineDto(line.CategoryId, line.Limit, line.Rollover, carried, used, line.Limit + carried - used);
        }).ToList();

        var total = rows.Where(r => r.Date >= period.From).Sum(r => r.Total);
        var limit = budget?.Cap ?? lines.Sum(l => l.Limit + l.Carried);
        var counted = budget?.Cap is null ? lines.Sum(l => l.Spent) : total;
        var canEdit = await CanEditAsync(scope, ct);

        return new BudgetDto(
            calendar.Currency, period.From, period.To, budget is not null, canEdit,
            canEdit && IsEmpty(budget) && !IsEmpty(await FindAsync(calendar.Before(period), scope, ct)),
            budget?.Cap, limit, counted, limit - counted, total, lines,
            unbudgeted.Select(u => new CategoryTotalDto(u.Key, u.Value)).OrderByDescending(u => u.Total).ToList());
    }

    public async Task<BudgetDto> SaveAsync(DateOnly date, BudgetScope scope, SaveBudgetRequest request, CancellationToken ct)
    {
        await RequireEditorAsync(scope, ct);
        var period = (await CalendarAsync(ct)).Containing(date);
        var budget = await FindAsync(period, scope, ct);
        await CheckCategoriesAsync(request.Lines, budget, ct);

        var lines = request.Lines.Select(l => new BudgetLine { CategoryId = l.CategoryId, Limit = Money(l.Limit), Rollover = l.Rollover });
        await StoreAsync(budget, period, scope, request.Cap is { } cap ? Money(cap) : null, lines, ct);
        return await GetAsync(date, scope, ct);
    }

    public async Task<BudgetDto> CopyFromPreviousAsync(DateOnly date, BudgetScope scope, CancellationToken ct)
    {
        await RequireEditorAsync(scope, ct);
        var calendar = await CalendarAsync(ct);
        var period = calendar.Containing(date);
        var budget = await FindAsync(period, scope, ct);
        if (!IsEmpty(budget)) throw new ConflictException("This month already has a budget.");
        var source = await FindAsync(calendar.Before(period), scope, ct);
        if (IsEmpty(source)) throw new NotFoundException("Last month has no budget to copy.");

        var usable = await db.Categories.Where(c => !c.IsArchived).ToDictionaryAsync(c => c.Id, c => c.ParentId, ct);
        var lines = source!.Lines.Where(l => usable.ContainsKey(l.CategoryId))
            .Select(l => new BudgetLine { CategoryId = l.CategoryId, Limit = l.Limit, Rollover = l.Rollover })
            .ToList();
        BudgetLine.FoldIntoParents(lines, usable); // a category may have moved under another since
        if (source.Cap is null && lines.Count == 0)
            throw new ConflictException("Nothing to copy: every category in last month's budget is archived.");
        await StoreAsync(budget, period, scope, source.Cap, lines, ct);
        return await GetAsync(date, scope, ct);
    }

    private async Task StoreAsync(Budget? budget, BudgetPeriod period, BudgetScope scope, decimal? cap, IEnumerable<BudgetLine> lines, CancellationToken ct)
    {
        if (budget is null)
        {
            // Never rewritten later: after a change of the budget month setting it would move the budget for good (D9).
            budget = new Budget
            {
                Visibility = scope == BudgetScope.Personal ? Visibility.Private : Visibility.Shared,
                PeriodStart = period.From,
            };
            db.Budgets.Add(budget);
        }
        else db.Entry(budget).Property(b => b.UpdatedAt).IsModified = true; // changed lines alone don't mark it
        budget.Cap = cap;

        // Changed in place: removing and re-adding the same key in one save confuses the change tracker.
        var wanted = lines.ToDictionary(l => l.CategoryId);
        budget.Lines.RemoveAll(l => !wanted.ContainsKey(l.CategoryId));
        foreach (var line in budget.Lines)
        {
            (line.Limit, line.Rollover) = (wanted[line.CategoryId].Limit, wanted[line.CategoryId].Rollover);
            wanted.Remove(line.CategoryId);
        }
        budget.Lines.AddRange(wanted.Values);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two saves of the same month at once; the unique indexes stop the second.
            throw new ConflictException("This budget was just changed. Reload and try again.");
        }
    }

    private async Task<Budget?> FindAsync(BudgetPeriod period, BudgetScope scope, CancellationToken ct)
    {
        var visibility = scope == BudgetScope.Personal ? Visibility.Private : Visibility.Shared;
        // By range, not by first day: a changed budget month setting must not hide what was planned.
        return await db.Budgets.Include(b => b.Lines)
            .Where(b => b.Visibility == visibility && b.PeriodStart >= period.From && b.PeriodStart <= period.To)
            .OrderBy(b => b.PeriodStart)
            .FirstOrDefaultAsync(ct);
    }

    private static bool IsEmpty(Budget? budget) => budget is null || (budget.Cap is null && budget.Lines.Count == 0);

    private static decimal Money(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    private async Task<Calendar> CalendarAsync(CancellationToken ct)
    {
        var settings = await db.HouseholdSettings.AsNoTracking().SingleAsync(ct);
        return new(settings.BudgetMonthMode, settings.BudgetMonthStartDay, (await household.GetAsync(ct)).HomeCurrency);
    }

    private async Task<bool> CanEditAsync(BudgetScope scope, CancellationToken ct)
    {
        if (scope == BudgetScope.Personal) return true;
        var userId = current.RequireUserId();
        return await db.HouseholdMembers.AnyAsync(m => m.UserId == userId && m.IsActive && m.Role == MemberRole.Owner, ct);
    }

    private async Task RequireEditorAsync(BudgetScope scope, CancellationToken ct)
    {
        if (!await CanEditAsync(scope, ct)) throw new ForbiddenException("Only the household owner can change the household budget.");
    }

    private async Task CheckCategoriesAsync(IReadOnlyList<SaveBudgetLine> lines, Budget? budget, CancellationToken ct)
    {
        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);
        var listed = lines.Select(l => l.CategoryId).ToHashSet();
        foreach (var line in lines)
        {
            if (!categories.TryGetValue(line.CategoryId, out var category) || category.Kind != CategoryKind.Expense)
                throw new AppValidationException("lines", "Pick expense categories only.");
            if (category.IsArchived && budget?.Lines.Any(l => l.CategoryId == category.Id) != true)
                throw new AppValidationException("lines", $"{category.Name} is archived.");
            if (category.ParentId is { } parentId && listed.Contains(parentId))
                throw new AppValidationException("lines", $"{categories[parentId].Name} already covers {category.Name}. Keep one of the two.");
        }
    }

    /// <summary>
    /// Each expense counts once: on its own category's line, else on its parent's, else as unbudgeted. That holds even
    /// if a category was moved under another after both got lines.
    /// </summary>
    private static Dictionary<int, decimal> SpentByLine(
        IReadOnlyList<DaySpend> rows, BudgetPeriod period, Budget? budget,
        IReadOnlyDictionary<int, int?> parents, out Dictionary<int, decimal> unbudgeted)
    {
        var lines = budget?.Lines.Select(l => l.CategoryId).ToHashSet() ?? [];
        var spent = new Dictionary<int, decimal>();
        unbudgeted = [];
        foreach (var row in rows.Where(r => r.Date >= period.From && r.Date <= period.To))
        {
            var parent = parents.GetValueOrDefault(row.CategoryId);
            var line = lines.Contains(row.CategoryId) ? row.CategoryId : parent is { } p && lines.Contains(p) ? p : (int?)null;
            var (into, key) = line is { } id ? (spent, id) : (unbudgeted, row.CategoryId);
            into[key] = into.GetValueOrDefault(key) + row.Total;
        }
        return spent;
    }

    /// <summary>What the months in <paramref name="history"/> (newest first) hand on to the month after them.</summary>
    private static decimal Carried(int categoryId, List<(Budget Budget, Dictionary<int, decimal> Spent)> history)
    {
        var chain = new List<(BudgetLine Line, decimal Spent)>();
        foreach (var (budget, spent) in history)
        {
            if (budget.Lines.FirstOrDefault(l => l.CategoryId == categoryId) is not { } line) break;
            chain.Add((line, spent.GetValueOrDefault(categoryId)));
            if (!line.Rollover) break;
        }
        var carried = 0m;
        for (var i = chain.Count - 1; i >= 0; i--)
            carried = chain[i].Line.Limit + (chain[i].Line.Rollover ? carried : 0) - chain[i].Spent;
        return carried;
    }
}
