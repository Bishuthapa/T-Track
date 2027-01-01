using TTrack.API.Modules.Reports.Dtos;

namespace TTrack.API.Modules.Budgets.Dtos;

public enum BudgetScope
{
    /// <summary>Spending on Shared accounts. Everyone sees it; the household owner edits it.</summary>
    Household,

    /// <summary>Spending from my own accounts. Only I see it.</summary>
    Personal,
}

public sealed record SaveBudgetRequest(decimal? Cap, IReadOnlyList<SaveBudgetLine> Lines);

public sealed record SaveBudgetLine(int CategoryId, decimal Limit, bool Rollover = false);

/// <param name="Carried">From earlier months when the line rolls over; negative when they were overspent.</param>
/// <param name="Left">Limit + Carried - Spent. Negative when over.</param>
public sealed record BudgetLineDto(int CategoryId, decimal Limit, bool Rollover, decimal Carried, decimal Spent, decimal Left);

/// <param name="Limit">The cap when there is one, otherwise the lines added up (with what they carried).</param>
/// <param name="Spent">What counts against <paramref name="Limit"/>: everything with a cap, otherwise the lines' spending.</param>
/// <param name="TotalSpent">Every expense of the month in this scope: the category report's total.</param>
/// <param name="Unbudgeted">Spending in categories no line covers.</param>
public sealed record BudgetDto(
    string Currency,
    DateOnly From,
    DateOnly To,
    bool Exists,
    bool CanEdit,
    bool CanCopy,
    decimal? Cap,
    decimal Limit,
    decimal Spent,
    decimal Left,
    decimal TotalSpent,
    IReadOnlyList<BudgetLineDto> Lines,
    IReadOnlyList<CategoryTotalDto> Unbudgeted);
