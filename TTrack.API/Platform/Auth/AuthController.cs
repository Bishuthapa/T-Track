using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using TTrack.API.Platform.Errors;

namespace TTrack.API.Platform.Auth;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting(RateLimits.Auth)]
public sealed class AuthController(IAuthService auth, IOptions<AuthOptions> options) : ControllerBase
{
    private const string CookiePath = "/api/v1/auth";
    private string RefreshCookie => options.Value.RefreshCookieName;

    [HttpGet("registration-status")]
    [AllowAnonymous]
    public Task<RegistrationStatusDto> RegistrationStatus(CancellationToken ct) => auth.GetRegistrationStatusAsync(ct);

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<AuthResponse> Register(RegisterRequest request, CancellationToken ct) =>
        WithCookie(await auth.RegisterAsync(request, ct));

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<AuthResponse> Login(LoginRequest request, CancellationToken ct) =>
        WithCookie(await auth.LoginAsync(request, ct));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<AuthResponse> Refresh(CancellationToken ct)
    {
        try
        {
            return WithCookie(await auth.RefreshAsync(Request.Cookies[RefreshCookie], ct));
        }
        catch (UnauthorizedException)
        {
            // Only a refused session clears the cookie. A database hiccup (500) must not sign this device out.
            ClearCookie();
            throw;
        }
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Request.Cookies[RefreshCookie], ct);
        ClearCookie();
        return NoContent();
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(request, Request.Cookies[RefreshCookie], ct);
        return NoContent();
    }

    private AuthResponse WithCookie(AuthResult result)
    {
        Response.Cookies.Append(RefreshCookie, result.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = CookiePath,
            Expires = result.RefreshExpiresAt,
            IsEssential = true,
        });
        return result.Response;
    }

    private void ClearCookie() =>
        Response.Cookies.Delete(RefreshCookie, new CookieOptions { Path = CookiePath, Secure = true, SameSite = SameSiteMode.Strict, HttpOnly = true });
}

public static class RateLimits
{
    public const string Auth = "auth";

    /// <summary>
    /// Who a request counts against. Normally the client IP (after X-Forwarded-For is applied). But when the request
    /// reaches the API from loopback — i.e. through `tailscale serve` without a forwarded client address — every family
    /// member would share 127.0.0.1 and one bucket, so use the tailnet identity Tailscale adds instead. Only trusted
    /// from loopback: nobody on the network can set it.
    /// </summary>
    public static string PartitionKey(HttpContext http)
    {
        var ip = http.Connection.RemoteIpAddress;
        if (ip is not null && System.Net.IPAddress.IsLoopback(ip)
            && http.Request.Headers.TryGetValue("Tailscale-User-Login", out var login)
            && !string.IsNullOrWhiteSpace(login))
        {
            return $"tailscale:{login}";
        }
        return ip?.ToString() ?? "unknown";
    }
}
