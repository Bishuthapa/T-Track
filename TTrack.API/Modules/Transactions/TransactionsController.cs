using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Services;

namespace TTrack.API.Modules.Transactions;

[ApiController]
[Authorize]
[Route("api/v1/transactions")]
public sealed class TransactionsController(ITransactionService transactions) : ControllerBase
{
    [HttpGet]
    public Task<TransactionListDto> List([FromQuery] TransactionFilter filter, CancellationToken ct) => transactions.ListAsync(filter, ct);

    [HttpGet("payees")]
    public Task<IReadOnlyList<PayeeSuggestionDto>> Payees(string? q, CancellationToken ct) => transactions.PayeesAsync(q, ct);

    [HttpGet("{id:int}")]
    public Task<TransactionDto> Get(int id, CancellationToken ct) => transactions.GetAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<TransactionDto>> Create(SaveTransactionRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await transactions.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    public Task<TransactionDto> Update(int id, SaveTransactionRequest request, CancellationToken ct) => transactions.UpdateAsync(id, request, ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await transactions.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/restore")]
    public Task<TransactionDto> Restore(int id, CancellationToken ct) => transactions.RestoreAsync(id, ct);
}
