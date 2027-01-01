using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Budgets.Dtos;
using TTrack.API.Modules.Budgets.Services;

namespace TTrack.API.Modules.Budgets;

/// <summary><c>date</c> is any day of the budget month wanted; the answer says where that month starts and ends.</summary>
[ApiController]
[Authorize]
[Route("api/v1/budgets/{date}")]
public sealed class BudgetsController(IBudgetService budgets) : ControllerBase
{
    [HttpGet]
    public Task<BudgetDto> Get(DateOnly date, CancellationToken ct, [FromQuery] BudgetScope scope = BudgetScope.Household) =>
        budgets.GetAsync(date, scope, ct);

    [HttpPut]
    public Task<BudgetDto> Save(DateOnly date, SaveBudgetRequest request, CancellationToken ct, [FromQuery] BudgetScope scope = BudgetScope.Household) =>
        budgets.SaveAsync(date, scope, request, ct);

    [HttpPost("copy-from-previous")]
    public Task<BudgetDto> Copy(DateOnly date, CancellationToken ct, [FromQuery] BudgetScope scope = BudgetScope.Household) =>
        budgets.CopyFromPreviousAsync(date, scope, ct);
}
