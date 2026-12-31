using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using TTrack.API.Platform.Auth;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Auth;

[Collection("api")]
public sealed class MobileAuthTests(ApiFixture fixture) : IAsyncLifetime
{
    private const string Email = "owner@example.com";

    public Task InitializeAsync() => fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(HttpClient Client, MobileAuthResponse Auth)> SignInAsync()
    {
        await Family.RegisterAsync(fixture.Factory, Email, "Owner", householdName: "Home");
        var (client, cookies) = fixture.Factory.NewBrowser();
        var response = await client.PostAsJsonAsync("/api/v1/auth/mobile/login", new LoginRequest(Email, Family.Password), Family.Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
        cookies.Count.Should().Be(0);
        return (client, (await response.Content.ReadFromJsonAsync<MobileAuthResponse>(Family.Json))!);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? token) =>
        client.PostAsJsonAsync("/api/v1/auth/mobile/refresh", new MobileTokenRequest(token), Family.Json);

    [Fact]
    public async Task Login_returns_tokens_in_the_body_and_the_access_token_works()
    {
        var (client, auth) = await SignInAsync();

        auth.RefreshToken.Should().NotBeNullOrEmpty();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        (await client.GetAsync("/api/v1/accounts")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_rotates_the_token()
    {
        var (client, auth) = await SignInAsync();

        var response = await RefreshAsync(client, auth.RefreshToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var next = (await response.Content.ReadFromJsonAsync<MobileAuthResponse>(Family.Json))!;
        next.RefreshToken.Should().NotBe(auth.RefreshToken);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var (client, auth) = await SignInAsync();

        var logout = await client.PostAsJsonAsync("/api/v1/auth/mobile/logout", new MobileTokenRequest(auth.RefreshToken), Family.Json);

        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await RefreshAsync(client, auth.RefreshToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>The guard that matters: a web session's cookie is worth nothing here, so no script can trade it for a token.</summary>
    [Fact]
    public async Task The_web_cookie_is_not_accepted()
    {
        var web = await Family.RegisterAsync(fixture.Factory, Email, "Owner", householdName: "Home");

        var response = await RefreshAsync(web.Client, null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
