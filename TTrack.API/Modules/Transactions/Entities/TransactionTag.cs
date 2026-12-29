namespace TTrack.API.Modules.Transactions.Entities;

/// <summary>
/// A free-form label on one entry (CATEGORIES D5). Kept per entry, with no household-wide tag table, so a tag used only
/// on someone's Private money never appears to anyone else. It has no query filter of its own: always reach it through
/// entries the caller can see.
/// </summary>
public class TransactionTag
{
    public int TransactionId { get; set; }
    public string Name { get; set; } = "";

    public const int MaxLength = 30;
    public const int MaxPerEntry = 10;

    /// <summary>Trimmed, without the leading '#', no blanks or repeats.</summary>
    public static List<string> Clean(IEnumerable<string?>? tags) =>
        (tags ?? []).Select(t => (t ?? "").Trim().TrimStart('#').Trim()).Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
