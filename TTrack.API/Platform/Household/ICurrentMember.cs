using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Platform.Household;

/// <summary>
/// The signed-in household member. The ONLY way code learns the current user id, household id or role
/// (CONVENTIONS Rule 2) — never from a request body.
/// </summary>
public interface ICurrentMember
{
    bool IsAuthenticated { get; }
    string? UserId { get; }
    int? HouseholdId { get; }
    MemberRole? Role { get; }

    string RequireUserId() => UserId ?? throw new InvalidOperationException("No signed-in member.");
    int RequireHouseholdId() => HouseholdId ?? throw new InvalidOperationException("No signed-in member.");
}
