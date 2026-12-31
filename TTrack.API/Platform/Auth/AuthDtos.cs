using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Platform.Auth;

public sealed record RegisterRequest(
    string Email,
    string Password,
    string DisplayName,
    string? InviteCode,
    string? HouseholdName);

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record RegistrationStatusDto(bool HouseholdExists, bool OpenRegistration);

public sealed record MeDto(
    string UserId,
    string Email,
    string DisplayName,
    int HouseholdId,
    string HouseholdName,
    MemberRole Role);

/// <summary>Body of login / register / refresh. The refresh token itself travels only in the HTTP-only cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, MeDto User);

/// <summary>Internal: what AuthService hands the controller, which turns the refresh token into a cookie.</summary>
public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTime RefreshExpiresAt);

/// <summary>Phone app only: the refresh token it holds in the secure store.</summary>
public sealed record MobileTokenRequest(string? RefreshToken);

/// <summary>Phone app only: <see cref="AuthResponse"/> plus the refresh token, which the web never sees.</summary>
public sealed record MobileAuthResponse(
    string AccessToken,
    DateTime ExpiresAt,
    MeDto User,
    string RefreshToken,
    DateTime RefreshExpiresAt);
