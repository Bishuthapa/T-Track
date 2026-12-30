using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace TTrack.API.Platform.Auth;

/// <summary>
/// Sign-in for the phone app (MOBILE-APP D6). The app has no same-origin cookie, so the refresh token travels in the
/// body and lives in the phone's secure store. These endpoints never read or write the web app's cookie: a script
/// running in the web app therefore cannot use them to get at the browser's session.
/// </summary>
[ApiController]
[Route("api/v1/auth/mobile")]
[EnableRateLimiting(RateLimits.Auth)]
[AllowAnonymous]
public sealed class MobileAuthController(IAuthService auth) : ControllerBase
{
    [HttpPost("login")]
    public async Task<MobileAuthResponse> Login(LoginRequest request, CancellationToken ct) =>
        ToBody(await auth.LoginAsync(request, ct));

    [HttpPost("refresh")]
    public async Task<MobileAuthResponse> Refresh(MobileTokenRequest request, CancellationToken ct) =>
        ToBody(await auth.RefreshAsync(request.RefreshToken, ct));

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(MobileTokenRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(request.RefreshToken, ct);
        return NoContent();
    }

    private static MobileAuthResponse ToBody(AuthResult result) => new(
        result.Response.AccessToken, result.Response.ExpiresAt, result.Response.User,
        result.RefreshToken, result.RefreshExpiresAt);
}
