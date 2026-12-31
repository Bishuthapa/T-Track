using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Services;

namespace TTrack.API.Modules.Transactions;

[ApiController]
[Authorize]
[Route("api/v1/tags")]
public sealed class TagsController(ITransactionService transactions, ITagService tags) : ControllerBase
{
    /// <summary>The tags used most on entries the caller can see in full.</summary>
    [HttpGet]
    public Task<IReadOnlyList<string>> List(string? q, CancellationToken ct) => transactions.TagsAsync(q, ct);

    [HttpPut]
    public async Task<IActionResult> Rename(RenameTagRequest request, CancellationToken ct)
    {
        await tags.RenameAsync(request.Name, request.NewName, ct);
        return NoContent();
    }

    /// <summary>The name travels in the query: a tag may hold characters a path can't.</summary>
    [HttpDelete]
    public async Task<IActionResult> Delete(string name, CancellationToken ct)
    {
        await tags.DeleteAsync(name, ct);
        return NoContent();
    }
}
