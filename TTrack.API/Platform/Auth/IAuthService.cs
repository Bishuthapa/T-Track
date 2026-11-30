namespace TTrack.API.Platform.Auth;

public interface IAuthService
{
    Task<RegistrationStatusDto> GetRegistrationStatusAsync(CancellationToken ct);
    Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<AuthResult> RefreshAsync(string? rawRefreshToken, CancellationToken ct);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken ct);

    /// <summary>Changes the password and signs out every other session (keeps the family of <paramref name="rawRefreshToken"/>).</summary>
    Task ChangePasswordAsync(ChangePasswordRequest request, string? rawRefreshToken, CancellationToken ct);
}
