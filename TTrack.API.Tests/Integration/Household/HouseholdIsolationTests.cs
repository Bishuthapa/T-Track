using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using TTrack.API.Platform.Household;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Household;

/// <summary>TESTING.md must-have #2(a): another household's rows are invisible — 404, never 403.</summary>
[Collection("api")]
public sealed class HouseholdIsolationTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(Session A, Session B)> TwoHouseholdsAsync()
    {
        // A second household can only be created with open registration on (AUTH-AND-SETTINGS D3).
        var open = fx.Factory.WithWebHostBuilder(b => b.UseSetting("Auth:AllowOpenRegistration", "true"));
        var a = await Family.RegisterAsync(fx.Factory, "a@example.com", "A", householdName: "A family");
        var bClient = open.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await bClient.PostAsJsonAsync("/api/v1/auth/register",
            new TTrack.API.Platform.Auth.RegisterRequest("b@example.com", Family.Password, "B", null, "B family"), Family.Json);
        response.EnsureSuccessStatusCode();
        // B continues on the normal factory; the token is valid there too (same key and database).
        var b = await LoginAsync("b@example.com");
        return (a, b);
    }

    private async Task<Session> LoginAsync(string email)
    {
        var (client, cookies) = fx.Factory.NewBrowser();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new TTrack.API.Platform.Auth.LoginRequest(email, Family.Password), Family.Json);
        response.EnsureSuccessStatusCode();
        var session = new Session(client, cookies, await response.ReadAsync<TTrack.API.Platform.Auth.AuthResponse>());
        session.Use(session.Auth);
        return session;
    }

    [Fact]
    public async Task Each_household_sees_only_its_own_members()
    {
        var (a, b) = await TwoHouseholdsAsync();

        var seenByA = await a.Client.GetFromJsonAsync<HouseholdDto>("/api/v1/household", Family.Json);
        var seenByB = await b.Client.GetFromJsonAsync<HouseholdDto>("/api/v1/household", Family.Json);

        seenByA!.Members.Should().ContainSingle().Which.UserId.Should().Be(a.Me.UserId);
        seenByB!.Members.Should().ContainSingle().Which.UserId.Should().Be(b.Me.UserId);
        seenByA.Id.Should().NotBe(seenByB.Id);
    }

    [Fact]
    public async Task Owner_of_one_household_cannot_touch_another_households_member_or_invite()
    {
        var (a, b) = await TwoHouseholdsAsync();
        var aInvite = await (await a.Client.PostAsync("/api/v1/household/invites", null)).ReadAsync<CreatedInviteDto>();

        (await b.Client.PutAsJsonAsync($"/api/v1/household/members/{a.Me.UserId}", new UpdateMemberRequest("Hacked", null, null), Family.Json))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await b.Client.DeleteAsync($"/api/v1/household/invites/{aInvite.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await b.Client.GetFromJsonAsync<List<InviteDto>>("/api/v1/household/invites", Family.Json)).Should().BeEmpty();
    }

    [Fact]
    public async Task Settings_change_in_one_household_does_not_leak_into_another()
    {
        var (a, b) = await TwoHouseholdsAsync();
        await a.Client.PutAsJsonAsync("/api/v1/household/settings",
            new HouseholdSettingsDto("USD", "UTC", TTrack.API.Platform.Household.Entities.BudgetMonthMode.BsMonth, null, false), Family.Json);

        (await b.Client.GetFromJsonAsync<HouseholdSettingsDto>("/api/v1/household/settings", Family.Json))!
            .HomeCurrency.Should().Be("NPR");
    }
}
