namespace TTrack.API.Modules.Transactions.Services;

public interface ITagService
{
    /// <summary>Gives a tag a new name on every entry the caller sees in full, merging with that name where both exist.</summary>
    Task RenameAsync(string name, string newName, CancellationToken ct);

    /// <summary>Takes a tag off every entry the caller sees in full. The entries stay.</summary>
    Task DeleteAsync(string name, CancellationToken ct);
}
