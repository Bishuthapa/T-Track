using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Services;

namespace TTrack.API.Modules.Categories;

/// <summary>Read-only in Phase 1. Not paged: a short pick list the forms need whole.</summary>
[ApiController]
[Authorize]
[Route("api/v1/categories")]
public sealed class CategoriesController(ICategoryService categories) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CategoryDto>> List(CancellationToken ct) => categories.ListAsync(ct);
}
