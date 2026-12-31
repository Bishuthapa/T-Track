using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Entities;

namespace TTrack.API.Modules.Categories.Services;

public interface ICategoryService
{
    /// <summary>All categories in display order: each parent followed by its children.</summary>
    Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct);

    Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken ct);

    /// <summary>Renames a category, or moves it under another top-level one.</summary>
    Task<CategoryDto> UpdateAsync(int id, UpdateCategoryRequest request, CancellationToken ct);

    /// <summary>Swaps it with the neighbour above or below, among categories of the same parent.</summary>
    Task MoveAsync(int id, bool up, CancellationToken ct);

    /// <summary>Hides it, with its subcategories, from pick lists. Past entries keep it.</summary>
    Task ArchiveAsync(int id, CancellationToken ct);

    /// <summary>Brings it back, with its parent when that is archived too.</summary>
    Task UnarchiveAsync(int id, CancellationToken ct);

    /// <summary>Household owner only: moves every entry to <paramref name="targetId"/> and archives this one. Can't be undone.</summary>
    Task MergeAsync(int id, int targetId, CancellationToken ct);

    /// <summary>The category transfer fees are booked under.</summary>
    Task<Category> GetBankFeesAsync(CancellationToken ct);

    /// <summary>Adds the default list to a household that was just created. Saves, inside the caller's transaction.</summary>
    Task SeedAsync(int householdId, string createdByUserId, CancellationToken ct);
}
