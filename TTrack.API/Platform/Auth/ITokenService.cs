using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Platform.Auth;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(AppUser user, HouseholdMember member);

    /// <summary>New random refresh token. Returns the raw value (goes in the cookie) and its hash (goes in the database).</summary>
    (string Raw, string Hash) CreateRefreshToken();

    string Hash(string raw);
}
