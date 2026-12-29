namespace TTrack.API.Platform.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "ttrack";
    public string Audience { get; set; } = "ttrack";
    /// <summary>HMAC-SHA256 key, at least 32 bytes. Never in git: user-secrets in dev, env var Jwt__SigningKey in prod.</summary>
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
}

public sealed class AuthOptions
{
    public const string Section = "Auth";
    /// <summary>
    /// AUTH-AND-SETTINGS D3: false (default) = only the very first registration may create a household; everyone
    /// after that needs an invite code. true = anyone may register and get a new household.
    /// </summary>
    public bool AllowOpenRegistration { get; set; }
    /// <summary>Requests per minute per IP on /api/v1/auth/*.</summary>
    public int RateLimitPerMinute { get; set; } = 10;
    public int InviteValidHours { get; set; } = 48;
    /// <summary>
    /// Browsers don't separate cookies by port, so staging and production on the same PC need different names;
    /// with one name, signing in to either would sign you out of the other. deploy.ps1 sets it.
    /// </summary>
    public string RefreshCookieName { get; set; } = "ttrack_refresh";
}
