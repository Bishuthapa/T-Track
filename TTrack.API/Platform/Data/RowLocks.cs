using Microsoft.EntityFrameworkCore;

namespace TTrack.API.Platform.Data;

public static class RowLocks
{
    /// <summary>
    /// Holds these rows until the current transaction ends, so a rule checked now is still true when we save. Anything
    /// that adds or changes an entry locks its accounts; so does anything that changes an account. The two therefore
    /// take turns, e.g. archiving can't slip in between "is it archived?" and the save.
    /// <para>An UPDATE that changes nothing is the portable way to lock a row (CONVENTIONS Rule 13). Always in id order,
    /// so two transfers in opposite directions can't wait for each other. Read what you need AFTER this call. Rows the
    /// query filters hide are not touched; the caller's own lookup then reports them as not found.</para>
    /// </summary>
    public static async Task LockAsync<T>(this IQueryable<T> rows, IEnumerable<int?> ids, CancellationToken ct) where T : HouseholdEntity
    {
        foreach (var id in ids.OfType<int>().Distinct().Order())
            await rows.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, x => x.IsDeleted), ct);
    }
}
