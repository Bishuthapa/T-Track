using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using TTrack.API.Platform.Auth;
using TTrack.API.Platform.Household;

namespace TTrack.API.Tests.Infrastructure;

/// <summary>A signed-in person: their own HttpClient (own cookie jar) with the access token attached.</summary>
public sealed class Session(HttpClient client, CookieContainer cookies, AuthResponse auth)
{
    public HttpClient Client { get; } = client;

    /// <summary>The current raw refresh token from this session's cookie jar.</summary>
    public string RefreshToken =>
        cookies.GetCookies(new Uri("https://localhost/api/v1/auth"))[Family.RefreshCookie]?.Value ?? "";
    public AuthResponse Auth { get; private set; } = auth;
    public MeDto Me => Auth.User;

    public void Use(AuthResponse auth)
    {
        Auth = auth;
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
    }
}

/// <summary>
/// Builds the standard family used by isolation tests (TESTING.md): an Owner and a Member in one household,
/// created through the real API (register → invite → register with code).
/// </summary>
public static class Family
{
    public static readonly string RefreshCookie = new AuthOptions().RefreshCookieName;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public const string Password = "correct horse battery";

    public static async Task<Session> RegisterAsync(ApiFactory factory, string email, string name, string? inviteCode = null, string? householdName = null)
    {
        var (client, cookies) = factory.NewBrowser();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest(email, Password, name, inviteCode, householdName), Json);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        var session = new Session(client, cookies, auth);
        session.Use(auth);
        return session;
    }

    public static async Task<string> InviteAsync(Session owner)
    {
        var response = await owner.Client.PostAsync("/api/v1/household/invites", null);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CreatedInviteDto>(Json))!.Code;
    }

    public static async Task<(Session Owner, Session Member)> CreateAsync(ApiFactory factory, string prefix = "a")
    {
        var owner = await RegisterAsync(factory, $"{prefix}.owner@example.com", $"{prefix} Owner", householdName: $"{prefix} family");
        var code = await InviteAsync(owner);
        var member = await RegisterAsync(factory, $"{prefix}.member@example.com", $"{prefix} Member", inviteCode: code);
        return (owner, member);
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;
}
