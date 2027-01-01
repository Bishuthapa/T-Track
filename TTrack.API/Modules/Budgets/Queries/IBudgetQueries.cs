using TTrack.API.Modules.Budgets.Dtos;

namespace TTrack.API.Modules.Budgets.Queries;

public sealed record DaySpend(DateOnly Date, int CategoryId, decimal Total);

public interface IBudgetQueries
{
    /// <summary>Expenses per day and category that count for this scope, home currency only.</summary>
    Task<IReadOnlyList<DaySpend>> SpendingAsync(DateOnly from, DateOnly to, BudgetScope scope, string currency, CancellationToken ct);
}
