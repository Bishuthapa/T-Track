using Microsoft.AspNetCore.Identity;

namespace TTrack.API.Platform.Auth;

public class AppUser : IdentityUser
{
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Rotating refresh token (AUTH-AND-SETTINGS D2). Only the hash is stored. Every token descends from one sign-in
/// (<see cref="FamilyId"/>); presenting an already-rotated token revokes the whole family.
/// </summary>
public class RefreshToken
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public Guid FamilyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }
}

public static class TokenClaims
{
    public const string UserId = "sub";
    public const string HouseholdId = "hid";
    public const string Role = "role";
    public const string Name = "name";
    public const string Email = "email";
}
