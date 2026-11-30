using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Tests.Infrastructure;

namespace TTrack.API.Tests.Integration.Household;

[Collection("api")]
public sealed class HouseholdTests(ApiFixture fx) : IAsyncLifetime
{
    public Task InitializeAsync() => fx.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Both_members_see_the_same_household_and_member_list()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);

        var seenByOwner = await owner.Client.GetFromJsonAsync<HouseholdDto>("/api/v1/household", Family.Json);
        var seenByMember = await member.Client.GetFromJsonAsync<HouseholdDto>("/api/v1/household", Family.Json);

        seenByOwner.Should().BeEquivalentTo(seenByMember);
        seenByOwner!.Members.Select(m => m.Role).Should().Equal(MemberRole.Owner, MemberRole.Member);
    }

    [Fact]
    public async Task New_household_has_nepal_defaults()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "o@example.com", "O");
        var settings = await owner.Client.GetFromJsonAsync<HouseholdSettingsDto>("/api/v1/household/settings", Family.Json);
        settings.Should().Be(new HouseholdSettingsDto("NPR", "Asia/Kathmandu", BudgetMonthMode.AdMonth, null, true));
    }

    [Fact]
    public async Task Owner_can_change_household_settings_and_a_member_cannot()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var change = new HouseholdSettingsDto("NPR", "Asia/Kathmandu", BudgetMonthMode.FromDay, 25, false);

        (await member.Client.PutAsJsonAsync("/api/v1/household/settings", change, Family.Json))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var response = await owner.Client.PutAsJsonAsync("/api/v1/household/settings", change, Family.Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await member.Client.GetFromJsonAsync<HouseholdSettingsDto>("/api/v1/household/settings", Family.Json)).Should().Be(change);
    }

    [Fact]
    public async Task Salary_day_budget_month_needs_a_start_day_from_1_to_28()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "o@example.com", "O");
        var response = await owner.Client.PutAsJsonAsync("/api/v1/household/settings",
            new HouseholdSettingsDto("NPR", "Asia/Kathmandu", BudgetMonthMode.FromDay, 31, true), Family.Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>()).Errors.Should().ContainKey("budgetMonthStartDay");
    }

    [Fact]
    public async Task Only_the_owner_can_create_invites()
    {
        var (_, member) = await Family.CreateAsync(fx.Factory);
        (await member.Client.PostAsync("/api/v1/household/invites", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_cancelled_invite_cannot_be_used()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "o@example.com", "O");
        var created = await (await owner.Client.PostAsync("/api/v1/household/invites", null)).ReadAsync<CreatedInviteDto>();

        (await owner.Client.DeleteAsync($"/api/v1/household/invites/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var list = await owner.Client.GetFromJsonAsync<List<InviteDto>>("/api/v1/household/invites", Family.Json);
        list.Should().BeEmpty();
        var response = await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/register",
            new TTrack.API.Platform.Auth.RegisterRequest("x@example.com", Family.Password, "X", created.Code, null), Family.Json);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_deactivated_member_is_locked_out_at_once()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);

        (await owner.Client.PutAsJsonAsync($"/api/v1/household/members/{member.Me.UserId}",
            new UpdateMemberRequest(null, null, false), Family.Json)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Their still-unexpired access token stops working immediately...
        (await member.Client.GetAsync("/api/v1/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        // ...and they can't refresh or sign in again.
        (await member.Client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fx.Factory.NewClient().PostAsJsonAsync("/api/v1/auth/login",
            new TTrack.API.Platform.Auth.LoginRequest(member.Me.Email, Family.Password), Family.Json))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_demoted_owner_loses_owner_rights_without_signing_in_again()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        await owner.Client.PutAsJsonAsync($"/api/v1/household/members/{member.Me.UserId}", new UpdateMemberRequest(null, MemberRole.Owner, null), Family.Json);
        await member.Client.PutAsJsonAsync($"/api/v1/household/members/{owner.Me.UserId}", new UpdateMemberRequest(null, MemberRole.Member, null), Family.Json);

        // The old owner's token still says "Owner", but the database wins.
        (await owner.Client.PostAsync("/api/v1/household/invites", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.Client.PostAsync("/api/v1/household/invites", null)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task The_last_active_owner_cannot_step_down_or_be_deactivated()
    {
        var owner = await Family.RegisterAsync(fx.Factory, "o@example.com", "O");

        var demote = await owner.Client.PutAsJsonAsync($"/api/v1/household/members/{owner.Me.UserId}",
            new UpdateMemberRequest(null, MemberRole.Member, null), Family.Json);
        var deactivate = await owner.Client.PutAsJsonAsync($"/api/v1/household/members/{owner.Me.UserId}",
            new UpdateMemberRequest(null, null, false), Family.Json);

        demote.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await demote.ReadAsync<ValidationProblemDetails>()).Errors.Should().ContainKey("role");
        deactivate.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Each_person_keeps_their_own_preferences()
    {
        var (owner, member) = await Family.CreateAsync(fx.Factory);
        var mine = new UserSettingsDto(CalendarDisplay.BS, ThemePreference.Dark, ReportScope.Me);

        (await member.Client.PutAsJsonAsync("/api/v1/me/settings", mine, Family.Json)).EnsureSuccessStatusCode();

        (await member.Client.GetFromJsonAsync<UserSettingsDto>("/api/v1/me/settings", Family.Json)).Should().Be(mine);
        (await owner.Client.GetFromJsonAsync<UserSettingsDto>("/api/v1/me/settings", Family.Json))
            .Should().Be(new UserSettingsDto(CalendarDisplay.Both, ThemePreference.System, ReportScope.Household));
    }
}
