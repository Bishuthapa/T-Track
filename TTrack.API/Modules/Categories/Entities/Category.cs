using TTrack.API.Platform.Data;

namespace TTrack.API.Modules.Categories.Entities;

public enum CategoryKind
{
    Income = 0,
    Expense = 1,
}

/// <summary>Household-wide category, at most two levels deep. Phase 1 ships the seeded list; editing arrives in Phase 2.</summary>
public class Category : HouseholdEntity
{
    /// <summary><see cref="SystemKey"/> of the category transfer fees are booked under.</summary>
    public const string BankFeesKey = "bank-fees";

    public string Name { get; set; } = "";
    public CategoryKind Kind { get; set; }
    public int? ParentId { get; set; }
    public int SortOrder { get; set; }

    /// <summary>"#rrggbb", or none.</summary>
    public string? Color { get; set; }

    /// <summary>A PrimeIcons class such as "pi-car", or none.</summary>
    public string? Icon { get; set; }
    public bool IsArchived { get; set; }
    public bool IsSystem { get; set; }

    /// <summary>Stable handle for categories the code itself needs, so a rename doesn't break them.</summary>
    public string? SystemKey { get; set; }
}
