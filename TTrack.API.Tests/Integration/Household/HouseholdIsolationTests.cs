using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TTrack.API.Modules.Categories.Dtos;
using TTrack.API.Modules.Categories.Entities;
using TTrack.API.Platform.Household;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Household;

/// <summary>TESTING.md must-have #2(a): another household's rows are invisible — 404, never 403.</summary>
[Collection("api")]
public sealed class HouseholdIsolationTests(ApiFixture fx) : IAsyncLifetime
{
    // A second household can only be created with open registration on (AUTH-AND-SETTINGS D3). This extra in-memory
    // host is disposed after each test (review finding: it used to leak one host per test).
    private WebApplicationFactory<Program>? _open;

    public Task InitializeAsync() => fx.ResetAsync();

    public async Task DisposeAsync()
    {
        if (_open is not null) await _open.DisposeAsync();
    }

    [Fact]
    public async Task Another_households_categories_cannot_be_seen_or_changed()
    {
        var (a, b) = await TwoHouseholdsAsync();
        var mine = await a.PostOkAsync<CategoryDto>("/api/v1/categories", new CreateCategoryRequest("Only A", CategoryKind.Expense));
        var theirs = await b.CategoryAsync("Food");

        (await b.GetOkAsync<List<CategoryDto>>("/api/v1/categories")).Should().NotContain(c => c.Name == "Only A");
        (await b.Client.PutAsJsonAsync($"/api/v1/categories/{mine.Id}", new UpdateCategoryRequest("Taken"), Family.Json)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await b.Client.PostAsync($"/api/v1/categories/{mine.Id}/archive", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await b.Client.PostAsync($"/api/v1/categories/{mine.Id}/merge-into/{theirs}", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<(Session A, Session B)> TwoHouseholdsAsync()
    {
        _open = fx.Factory.WithWebHostBuilder(b => b.UseSetting("Auth:AllowOpenRegistration", "true"));
        var a = await Family.RegisterAsync(fx.Factory, "a@example.com", "A", householdName: "A family");
        using var bClient = _open.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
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
