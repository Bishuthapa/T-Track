namespace TTrack.API.Platform.Data;

/// <summary>
/// Base for every row that belongs to a household (CONVENTIONS Rule 2).
/// <see cref="HouseholdId"/> and <see cref="CreatedByUserId"/> are filled by <see cref="AppDbContext"/> from the
/// signed-in member on insert and can never change afterwards. Deleting one is a soft delete.
/// </summary>
public abstract class HouseholdEntity
{
    public int Id { get; set; }
    public int HouseholdId { get; set; }
    public string CreatedByUserId { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
}

public enum Visibility
{
    Shared = 0,
    Private = 1,
}

/// <summary>
/// A household row that is either Shared with every member or Private to its owner (accounts, loans, goals).
/// The global query filter hides another member's Private rows from everyone, the household Owner included.
/// </summary>
public interface IVisibleEntity
{
    string OwnerUserId { get; set; }
    Visibility Visibility { get; set; }
}
