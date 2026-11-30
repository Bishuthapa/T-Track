using TTrack.API.Platform.Auth;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Platform.Household;

/// <summary>Reads the member from the validated JWT. Role comes from the database on every request (see JwtEvents), not from the token.</summary>
public sealed class HttpCurrentMember(IHttpContextAccessor accessor) : ICurrentMember
{
    private System.Security.Claims.ClaimsPrincipal? User => accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public string? UserId => IsAuthenticated ? User!.FindFirst(TokenClaims.UserId)?.Value : null;

    public int? HouseholdId =>
        IsAuthenticated && int.TryParse(User!.FindFirst(TokenClaims.HouseholdId)?.Value, out var id) ? id : null;

    public MemberRole? Role =>
        IsAuthenticated && Enum.TryParse<MemberRole>(User!.FindFirst(TokenClaims.Role)?.Value, out var role) ? role : null;
}

/// <summary>No member: design-time tooling and anonymous paths.</summary>
public sealed class NoCurrentMember : ICurrentMember
{
    public static readonly NoCurrentMember Instance = new();
    public bool IsAuthenticated => false;
    public string? UserId => null;
    public int? HouseholdId => null;
    public MemberRole? Role => null;
}
