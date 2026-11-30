using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TTrack.API.Platform.Auth;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Platform.Time;

namespace TTrack.API.Platform.Household;

/// <summary>
/// Household, members, invites and settings (AUTH-AND-SETTINGS D3–D6). Every query here goes through the
/// household query filter, so another household's rows are simply invisible (404, never 403).
/// Owner-only actions check the role in the database, not the token.
/// </summary>
public sealed class HouseholdService(
    AppDbContext db,
    ICurrentMember current,
    IClock clock,
    IOptions<AuthOptions> authOptions) : IHouseholdService
{
    public async Task<HouseholdDto> GetAsync(CancellationToken ct)
    {
        var householdId = current.RequireHouseholdId();
        var name = await db.Households.Where(h => h.Id == householdId).Select(h => h.Name).SingleAsync(ct);
        var members = await (
                from m in db.HouseholdMembers
                join u in db.Users on m.UserId equals u.Id
                orderby m.Role, m.DisplayName
                select new MemberDto(m.UserId, m.DisplayName, u.Email ?? "", m.Role, m.IsActive, m.JoinedAt))
            .ToListAsync(ct);
        return new HouseholdDto(householdId, name, members);
    }

    public async Task<HouseholdDto> RenameAsync(RenameHouseholdRequest request, CancellationToken ct)
    {
        await RequireOwnerAsync(ct);
        var householdId = current.RequireHouseholdId();
        var household = await db.Households.SingleAsync(h => h.Id == householdId, ct);
        household.Name = request.Name.Trim();
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    public async Task<HouseholdSettingsDto> GetSettingsAsync(CancellationToken ct) => ToDto(await SettingsAsync(ct));

    public async Task<HouseholdSettingsDto> UpdateSettingsAsync(HouseholdSettingsDto request, CancellationToken ct)
    {
        await RequireOwnerAsync(ct);
        var settings = await SettingsAsync(ct);
        settings.HomeCurrency = request.HomeCurrency;
        settings.TimeZone = request.TimeZone;
        settings.BudgetMonthMode = request.BudgetMonthMode;
        settings.BudgetMonthStartDay = request.BudgetMonthStartDay;
        settings.IncludeLoansInNetWorth = request.IncludeLoansInNetWorth;
        await db.SaveChangesAsync(ct);
        return ToDto(settings);
    }

    public async Task<CreatedInviteDto> CreateInviteAsync(CancellationToken ct)
    {
        await RequireOwnerAsync(ct);
        var code = InviteCodes.Generate();
        var invite = new HouseholdInvite
        {
            CodeHash = InviteCodes.Hash(code),
            ExpiresAt = clock.UtcNow.AddHours(authOptions.Value.InviteValidHours),
        };
        db.HouseholdInvites.Add(invite);
        await db.SaveChangesAsync(ct);
        return new CreatedInviteDto(invite.Id, InviteCodes.Format(code), invite.ExpiresAt);
    }

    public async Task<IReadOnlyList<InviteDto>> ListInvitesAsync(CancellationToken ct)
    {
        await RequireOwnerAsync(ct);
        var now = clock.UtcNow;
        return await db.HouseholdInvites
            .Where(i => i.UsedByUserId == null && i.ExpiresAt > now)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new InviteDto(i.Id, i.CreatedAt, i.ExpiresAt))
            .ToListAsync(ct);
    }

    public async Task CancelInviteAsync(int id, CancellationToken ct)
    {
        await RequireOwnerAsync(ct);
        var invite = await db.HouseholdInvites.SingleOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Invite not found.");
        db.HouseholdInvites.Remove(invite); // soft delete (AppDbContext)
        await db.SaveChangesAsync(ct);
    }

    public async Task<MemberDto> UpdateMemberAsync(string userId, UpdateMemberRequest request, CancellationToken ct)
    {
        await RequireOwnerAsync(ct);
        var member = await db.HouseholdMembers.SingleOrDefaultAsync(m => m.UserId == userId, ct)
            ?? throw new NotFoundException("Member not found.");

        var losesOwner = member.Role == MemberRole.Owner && member.IsActive
                         && (request.Role is MemberRole.Member || request.IsActive == false);
        if (losesOwner)
        {
            var otherActiveOwners = await db.HouseholdMembers.CountAsync(m => m.Role == MemberRole.Owner && m.IsActive && m.UserId != userId, ct);
            if (otherActiveOwners == 0)
                throw new AppValidationException(request.Role is MemberRole.Member ? "role" : "isActive",
                    "The household needs at least one active owner. Make someone else an owner first.");
        }

        if (request.DisplayName is not null) member.DisplayName = request.DisplayName.Trim();
        if (request.Role is { } role) member.Role = role;
        if (request.IsActive is { } active) member.IsActive = active;

        await db.SaveChangesAsync(ct);
        if (request.IsActive == false)
            await AuthService.RevokeAllForUserAsync(db, member.UserId, clock.UtcNow, ct); // D6: signed out everywhere

        var email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleAsync(ct);
        return new MemberDto(member.UserId, member.DisplayName, email ?? "", member.Role, member.IsActive, member.JoinedAt);
    }

    public async Task<MeDto> GetMeAsync(CancellationToken ct)
    {
        var userId = current.RequireUserId();
        var householdId = current.RequireHouseholdId();
        var member = await db.HouseholdMembers.SingleAsync(m => m.UserId == userId, ct);
        var email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleAsync(ct);
        var householdName = await db.Households.Where(h => h.Id == householdId).Select(h => h.Name).SingleAsync(ct);
        return new MeDto(userId, email ?? "", member.DisplayName, householdId, householdName, member.Role);
    }

    public async Task<MeDto> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken ct)
    {
        var userId = current.RequireUserId();
        var member = await db.HouseholdMembers.SingleAsync(m => m.UserId == userId, ct);
        member.DisplayName = request.DisplayName.Trim();
        await db.SaveChangesAsync(ct);
        return await GetMeAsync(ct);
    }

    public async Task<UserSettingsDto> GetMySettingsAsync(CancellationToken ct)
    {
        var s = await MySettingsAsync(ct);
        return new UserSettingsDto(s.CalendarDisplay, s.Theme, s.DefaultReportScope);
    }

    public async Task<UserSettingsDto> UpdateMySettingsAsync(UserSettingsDto request, CancellationToken ct)
    {
        var s = await MySettingsAsync(ct);
        s.CalendarDisplay = request.CalendarDisplay;
        s.Theme = request.Theme;
        s.DefaultReportScope = request.DefaultReportScope;
        s.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return new UserSettingsDto(s.CalendarDisplay, s.Theme, s.DefaultReportScope);
    }

    private async Task<UserSettings> MySettingsAsync(CancellationToken ct)
    {
        var userId = current.RequireUserId();
        var s = await db.UserSettings.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (s is null)
        {
            s = new UserSettings { UserId = userId, UpdatedAt = clock.UtcNow };
            db.UserSettings.Add(s);
            await db.SaveChangesAsync(ct);
        }
        return s;
    }

    private async Task<HouseholdSettings> SettingsAsync(CancellationToken ct) =>
        await db.HouseholdSettings.SingleOrDefaultAsync(ct)
        ?? throw new InvalidOperationException("Household has no settings row.");

    private async Task RequireOwnerAsync(CancellationToken ct)
    {
        var userId = current.RequireUserId();
        var isOwner = await db.HouseholdMembers.AnyAsync(m => m.UserId == userId && m.IsActive && m.Role == MemberRole.Owner, ct);
        if (!isOwner) throw new ForbiddenException("Only the household owner can do this.");
    }

    private static HouseholdSettingsDto ToDto(HouseholdSettings s) =>
        new(s.HomeCurrency, s.TimeZone, s.BudgetMonthMode, s.BudgetMonthStartDay, s.IncludeLoansInNetWorth);
}
