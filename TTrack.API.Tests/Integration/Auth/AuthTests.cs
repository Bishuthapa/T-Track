using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TTrack.API.Platform.Auth;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Auth;

[Collection("api")]
public sealed class AuthTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Registration_status_reports_no_household_on_an_empty_install()
    {
        var status = await fx.Factory.NewClient().GetFromJsonAsync<RegistrationStatusDto>("/api/v1/auth/registration-status", Family.Json);
        status!.HouseholdExists.Should().BeFalse();
        status.OpenRegistration.Should().BeFalse();
    }

    [Fact]
    public async Task First_registration_creates_a_household_and_makes_the_person_its_owner()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "first@example.com", "First Person", householdName: "Thapa family");

        owner.Me.Role.Should().Be(MemberRole.Owner);
        owner.Me.HouseholdName.Should().Be("Thapa family");
        var me = await owner.Client.GetFromJsonAsync<MeDto>("/api/v1/me", Family.Json);
        me.Should().BeEquivalentTo(owner.Me);
    }

    [Fact]
    public async Task Household_name_defaults_from_the_person_name()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "first@example.com", "Bishu");
        owner.Me.HouseholdName.Should().Be("Bishu's household");
    }

    [Fact]
    public async Task Second_registration_without_an_invite_code_is_refused()
    {
        await Family.RegisterAsync(fx.Factory, "first@example.com", "First");

        var response = await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("stranger@example.com", Family.Password, "Stranger", null, null), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_valid_invite_code_joins_the_inviters_household_as_a_member()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);

        member.Me.Role.Should().Be(MemberRole.Member);
        member.Me.HouseholdId.Should().Be(owner.Me.HouseholdId);
    }

    [Fact]
    public async Task An_invite_code_works_only_once()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "owner@example.com", "Owner");
        var code = await Family.InviteAsync(owner);
        await Family.RegisterAsync(fx.Factory, "one@example.com", "One", inviteCode: code);

        var response = await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("two@example.com", Family.Password, "Two", code, null), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>()).Errors.Should().ContainKey("inviteCode");
    }

    [Fact]
    public async Task An_invite_code_expires_after_48_hours()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "owner@example.com", "Owner");
        var code = await Family.InviteAsync(owner);
        fx.Clock.Advance(TimeSpan.FromHours(49));

        var response = await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("late@example.com", Family.Password, "Late", code, null), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Invite_codes_match_regardless_of_case_and_dash()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "owner@example.com", "Owner");
        var code = await Family.InviteAsync(owner);

        var member = await Family.RegisterAsync(fx.Factory, "m@example.com", "M", inviteCode: code.Replace("-", "").ToLowerInvariant());
        member.Me.HouseholdId.Should().Be(owner.Me.HouseholdId);
    }

    [Fact]
    public async Task Validation_errors_come_back_keyed_by_field()
    {
        var response = await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("not-an-email", "short", "", "x", null), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadAsync<ValidationProblemDetails>();
        problem.Errors.Keys.Should().BeEquivalentTo(["email", "password", "displayName", "inviteCode"]);
    }

    [Fact]
    public async Task Duplicate_email_is_a_field_error()
    {
        await Family.RegisterAsync(fx.Factory, "same@example.com", "One");
        var response = await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("same@example.com", Family.Password, "Two", null, null), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>()).Errors.Should().ContainKey("email");
    }

    [Fact]
    public async Task Login_with_the_right_password_works_and_the_wrong_one_does_not()
    {
        await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var client = fx.Factory.NewClient();

        (await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", "wrong password"), Family.Json))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", Family.Password), Family.Json))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_against_the_right_password()
    {
        await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var client = fx.Factory.NewClient();
        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", "wrong password"), Family.Json);

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", Family.Password), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.ReadAsync<ProblemDetails>()).Detail.Should().Contain("Too many");
    }

    [Fact]
    public async Task Refresh_issues_a_new_access_token_from_the_cookie()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");

        var response = await me.Client.PostAsync("/api/v1/auth/refresh", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await response.ReadAsync<AuthResponse>();
        auth.AccessToken.Should().NotBe(me.Auth.AccessToken);
        auth.User.UserId.Should().Be(me.Me.UserId);
    }

    [Fact]
    public async Task Refresh_without_a_cookie_is_unauthorized()
    {
        (await fx.Factory.NewClient().PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Reusing_an_old_refresh_token_revokes_the_whole_session_family()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var stolen = me.RefreshToken;

        (await me.Client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.OK); // rotates

        // Attacker replays the old token later (outside the parallel-tab grace window).
        fx.Clock.Advance(TimeSpan.FromSeconds(11));
        var attacker = fx.Factory.NewClient();
        (await PostWithCookie(attacker, stolen)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // The legitimate (rotated) token is now dead too.
        (await me.Client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var token = me.RefreshToken;

        (await me.Client.PostAsync("/api/v1/auth/logout", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await PostWithCookie(fx.Factory.NewClient(), token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Changing_password_signs_out_other_sessions_but_keeps_this_one()
    {
        var phone = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var laptop = fx.Factory.NewClient();
        (await laptop.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", Family.Password), Family.Json))
            .EnsureSuccessStatusCode();

        (await phone.Client.PostAsJsonAsync("/api/v1/auth/change-password",
            new ChangePasswordRequest(Family.Password, "a brand new password"), Family.Json))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await laptop.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await phone.Client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", "a brand new password"), Family.Json))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Change_password_with_the_wrong_current_password_is_a_field_error()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var response = await me.Client.PostAsJsonAsync("/api/v1/auth/change-password",
            new ChangePasswordRequest("not my password", "a brand new password"), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>()).Errors.Should().ContainKey("currentPassword");
    }

    [Fact]
    public async Task Api_endpoints_need_a_token()
    {
        (await fx.Factory.NewClient().GetAsync("/api/v1/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_cookie_is_http_only_secure_and_strict()
    {
        var response = await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("me@example.com", Family.Password, "Me", null, null), Family.Json);

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(Family.RefreshCookie));
        cookie.ToLowerInvariant().Should().Contain("httponly").And.Contain("secure").And.Contain("samesite=strict").And.Contain("path=/api/v1/auth");
    }

    [Fact]
    public async Task A_token_replayed_seconds_after_rotation_gets_retry_and_the_session_survives()
    {
        // Two tabs, same cookie: tab A rotates, tab B's request with the old cookie arrives a moment later.
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var old = me.RefreshToken;
        (await me.Client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        var late = await PostWithCookie(fx.Factory.NewClient(), old);

        late.StatusCode.Should().Be(HttpStatusCode.Conflict);
        late.Headers.TryGetValues("Set-Cookie", out _).Should().BeFalse("a retry must not clear the shared cookie");
        (await me.Client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Parallel_refreshes_with_one_token_rotate_it_exactly_once()
    {
        // Review finding: rotation used to be read-then-write, so racing requests could each mint a new session.
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var token = me.RefreshToken;

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => PostWithCookie(fx.Factory.NewClient(), token)));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.OK).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);

        // The winner's new token is valid: nothing was revoked by the losers.
        var winner = responses.Single(r => r.StatusCode == HttpStatusCode.OK);
        var newToken = winner.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(Family.RefreshCookie))
            .Split(';')[0].Split('=', 2)[1];
        (await PostWithCookie(fx.Factory.NewClient(), newToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task One_invite_code_used_by_several_people_at_once_admits_exactly_one()
    {
        // Review finding: the invite used to be claimed with read-then-write.
        var owner = await Family.RegisterAsync(fx.Factory, "owner@example.com", "Owner");
        var code = await Family.InviteAsync(owner);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(i =>
            fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
                new RegisterRequest($"relative{i}@example.com", Family.Password, $"Relative {i}", code, null), Family.Json)));

        responses.Count(r => r.IsSuccessStatusCode).Should().Be(1);
        var household = await owner.Client.GetFromJsonAsync<TTrack.API.Platform.Household.HouseholdDto>("/api/v1/household", Family.Json);
        household!.Members.Should().HaveCount(2);
    }

    [Fact]
    public async Task Registering_while_signed_in_is_refused_not_a_server_error()
    {
        // Review finding: a bearer token on /register made the household write-guard throw (500).
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        var code = await Family.InviteAsync(me);

        var response = await me.Client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("other@example.com", Family.Password, "Other", code, null), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Expired_refresh_tokens_are_cleaned_up_at_the_next_sign_in()
    {
        var me = await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        await me.Client.PostAsync("/api/v1/auth/refresh", null); // two rows now: rotated + live
        fx.Clock.Advance(TimeSpan.FromDays(15)); // both past their 14-day expiry

        (await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", Family.Password), Family.Json))
            .EnsureSuccessStatusCode();

        using var scope = fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TTrack.API.Platform.Data.AppDbContext>();
        (await db.RefreshTokens.CountAsync(t => t.UserId == me.Me.UserId)).Should().Be(1);
    }

    [Fact]
    public async Task Staging_can_use_its_own_cookie_name_so_it_does_not_sign_production_out()
    {
        await Family.RegisterAsync(fx.Factory, "me@example.com", "Me");
        using var staging = fx.Factory.WithWebHostBuilder(b => b.UseSetting("Auth:RefreshCookieName", "ttrack_refresh_staging"));
        var client = staging.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("me@example.com", Family.Password), Family.Json);

        login.Headers.GetValues("Set-Cookie").Should().ContainSingle(c => c.StartsWith("ttrack_refresh_staging="));
        (await client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.OK); // and it reads it back
    }

    private static Task<HttpResponseMessage> PostWithCookie(HttpClient client, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", $"{Family.RefreshCookie}={refreshToken}");
        return client.SendAsync(request);
    }
}
