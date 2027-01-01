using TTrack.API.Modules.Budgets.Dtos;

namespace TTrack.API.Modules.Budgets.Services;

public interface IBudgetService
{
    /// <summary>The budget month containing <paramref name="date"/>, planned or not.</summary>
    Task<BudgetDto> GetAsync(DateOnly date, BudgetScope scope, CancellationToken ct);

    Task<BudgetDto> SaveAsync(DateOnly date, BudgetScope scope, SaveBudgetRequest request, CancellationToken ct);

    Task<BudgetDto> CopyFromPreviousAsync(DateOnly date, BudgetScope scope, CancellationToken ct);
}
