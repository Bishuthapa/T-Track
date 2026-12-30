using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Transactions.Services;

namespace TTrack.API.Modules.Transactions;

[ApiController]
[Authorize]
[Route("api/v1/tags")]
public sealed class TagsController(ITransactionService transactions) : ControllerBase
{
    /// <summary>The tags used most on entries the caller can see in full.</summary>
    [HttpGet]
    public Task<IReadOnlyList<string>> List(string? q, CancellationToken ct) => transactions.TagsAsync(q, ct);
}
