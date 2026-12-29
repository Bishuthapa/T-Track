namespace TTrack.API.Platform;

/// <summary>Standard list answer (CONVENTIONS Rule 8).</summary>
public record Paged<T>(IReadOnlyList<T> Items, int Total);

public static class Paging
{
    public const int MaxPageSize = 200;

    public static (int Page, int PageSize) Clamp(int page, int pageSize) =>
        (Math.Clamp(page, 1, 1_000_000), Math.Clamp(pageSize, 1, MaxPageSize));
}
