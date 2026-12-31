using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Services;

namespace TTrack.API.Modules.Categories;

/// <summary>Not paged: a short list the forms need whole. Nothing is ever deleted: categories are archived (CATEGORIES D4).</summary>
[ApiController]
[Authorize]
[Route("api/v1/categories")]
public sealed class CategoriesController(ICategoryService categories) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CategoryDto>> List(CancellationToken ct) => categories.ListAsync(ct);

    [HttpPost]
    public Task<CategoryDto> Create(CreateCategoryRequest request, CancellationToken ct) => categories.CreateAsync(request, ct);

    [HttpPut("{id:int}")]
    public Task<CategoryDto> Update(int id, UpdateCategoryRequest request, CancellationToken ct) => categories.UpdateAsync(id, request, ct);

    [HttpPost("{id:int}/move-up")]
    public async Task<IActionResult> MoveUp(int id, CancellationToken ct)
    {
        await categories.MoveAsync(id, up: true, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/move-down")]
    public async Task<IActionResult> MoveDown(int id, CancellationToken ct)
    {
        await categories.MoveAsync(id, up: false, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/archive")]
    public async Task<IActionResult> Archive(int id, CancellationToken ct)
    {
        await categories.ArchiveAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/unarchive")]
    public async Task<IActionResult> Unarchive(int id, CancellationToken ct)
    {
        await categories.UnarchiveAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/merge-into/{targetId:int}")]
    public async Task<IActionResult> Merge(int id, int targetId, CancellationToken ct)
    {
        await categories.MergeAsync(id, targetId, ct);
        return NoContent();
    }
}
