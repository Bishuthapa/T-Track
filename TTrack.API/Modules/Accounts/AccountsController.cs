using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Modules.Accounts.Services;
using TTrack.API.Platform;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Modules.Accounts;

[ApiController]
[Authorize]
[Route("api/v1/accounts")]
public sealed class AccountsController(IAccountService accounts) : ControllerBase
{
    /// <summary>Not paged: a family has a handful of accounts and every form needs them all.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AccountDto>> List(CancellationToken ct, bool includeArchived = false) => accounts.ListAsync(includeArchived, ct);

    [HttpGet("net-worth")]
    public Task<NetWorthDto> NetWorth(CancellationToken ct, ReportScope scope = ReportScope.Household, DateOnly? asOf = null) =>
        accounts.NetWorthAsync(scope, asOf, ct);

    [HttpGet("{id:int}")]
    public Task<AccountDetailDto> Get(int id, CancellationToken ct) => accounts.GetAsync(id, ct);

    [HttpGet("{id:int}/ledger")]
    public Task<Paged<LedgerEntryDto>> Ledger(int id, CancellationToken ct, DateOnly? from = null, DateOnly? to = null, int page = 1, int pageSize = 50) =>
        accounts.LedgerAsync(id, from, to, page, pageSize, ct);

    [HttpGet("{id:int}/balance")]
    public Task<BalanceDto> Balance(int id, CancellationToken ct, DateOnly? asOf = null) => accounts.BalanceAsync(id, asOf, ct);

    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create(SaveAccountRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await accounts.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    public Task<AccountDto> Update(int id, SaveAccountRequest request, CancellationToken ct) => accounts.UpdateAsync(id, request, ct);

    [HttpPost("{id:int}/archive")]
    public Task<AccountDto> Archive(int id, ArchiveAccountRequest request, CancellationToken ct) => accounts.ArchiveAsync(id, request.AdjustToZero, ct);

    [HttpPost("{id:int}/unarchive")]
    public Task<AccountDto> Unarchive(int id, CancellationToken ct) => accounts.UnarchiveAsync(id, ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await accounts.DeleteAsync(id, ct);
        return NoContent();
    }
}
