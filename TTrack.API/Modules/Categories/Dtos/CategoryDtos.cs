using TTrack.API.Modules.Categories.Entities;

namespace TTrack.API.Modules.Categories.Dtos;

public sealed record CategoryDto(int Id, string Name, CategoryKind Kind, int? ParentId, bool IsArchived);
