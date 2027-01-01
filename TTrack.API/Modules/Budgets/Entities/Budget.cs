using TTrack.API.Platform.Data;

namespace TTrack.API.Modules.Budgets.Entities;

/// <summary>
/// The plan for one budget month (BUDGETS D1). <see cref="Visibility"/> is the two scopes of D1a: Shared is the
/// household's budget, Private is one person's own, so the usual filters hide it from everyone else.
/// </summary>
public class Budget : HouseholdEntity, IVisibleEntity
{
    public string OwnerUserId { get; set; } = "";
    public Visibility Visibility { get; set; }

    /// <summary>First day of the budget month it was made for.</summary>
    public DateOnly PeriodStart { get; set; }

    /// <summary>Optional limit on everything spent in the month (D3).</summary>
    public decimal? Cap { get; set; }

    public List<BudgetLine> Lines { get; set; } = [];
}

/// <summary>A limit for one expense category; a parent's line covers its subcategories (D2).</summary>
public class BudgetLine
{
    public int BudgetId { get; set; }
    public int CategoryId { get; set; }
    public decimal Limit { get; set; }

    /// <summary>What was left over (or overspent) last month is added to this month's limit (D4).</summary>
    public bool Rollover { get; set; }

    /// <summary>D2: a parent's line covers its subcategories, so a child's limit listed beside it moves into it.</summary>
    public static void FoldIntoParents(List<BudgetLine> lines, IReadOnlyDictionary<int, int?> parentOf)
    {
        foreach (var child in lines.ToList())
        {
            var parent = lines.FirstOrDefault(l => l.CategoryId == parentOf.GetValueOrDefault(child.CategoryId));
            if (parent is null) continue;
            parent.Limit += child.Limit;
            lines.Remove(child);
        }
    }
}
