using TTrack.API.Modules.Categories.Entities;

namespace TTrack.API.Modules.Categories.Dtos;

/// <param name="IsProtected">The app books things under it itself (transfer fees), so it can't be archived or merged away.</param>
/// <param name="EntryCount">Entries the person asking can see. Other members' private ones are not counted.</param>
public sealed record CategoryDto(int Id, string Name, CategoryKind Kind, int? ParentId, bool IsArchived, bool IsProtected, int EntryCount,
    string? Color = null, string? Icon = null);

public sealed record CreateCategoryRequest(string Name, CategoryKind Kind, int? ParentId = null, string? Color = null, string? Icon = null);

/// <summary>The kind of a category never changes: its entries are income or expense.</summary>
public sealed record UpdateCategoryRequest(string Name, int? ParentId = null, string? Color = null, string? Icon = null);
