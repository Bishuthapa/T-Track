using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Entities;

namespace TTrack.API.Modules.Categories.Services;

public interface ICategoryService
{
    /// <summary>All categories in display order: each parent followed by its children.</summary>
    Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct);

    /// <summary>The category transfer fees are booked under.</summary>
    Task<Category> GetBankFeesAsync(CancellationToken ct);

    /// <summary>Adds the default list to a household that was just created. Saves, inside the caller's transaction.</summary>
    Task SeedAsync(int householdId, string createdByUserId, CancellationToken ct);
}
