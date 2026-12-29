using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TTrack.API.Modules.Categories.Services;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Household.Entities;
using TTrack.API.Platform.Time;
using HouseholdRow = TTrack.API.Platform.Household.Entities.Household;

namespace TTrack.API.Platform.Auth;

/// <summary>
/// Sign-in, registration and refresh-token rotation (AUTH-AND-SETTINGS D1–D6).
/// Most of this runs before anyone is signed in, so it reads household tables with IgnoreQueryFilters() and
/// always states the household it means explicitly.
/// </summary>
public sealed class AuthService(
    AppDbContext db,
    UserManager<AppUser> users,
    ITokenService tokens,
    ICategoryService categories,
    ICurrentMember current,
    IClock clock,
    IOptions<AuthOptions> authOptions,
    IOptions<JwtOptions> jwtOptions,
    ILogger<AuthService> logger) : IAuthService
{
    private const string BadCredentials = "Email or password is incorrect.";

    public async Task<RegistrationStatusDto> GetRegistrationStatusAsync(CancellationToken ct) =>
        new(await db.Households.AnyAsync(ct), authOptions.Value.AllowOpenRegistration);

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        // A valid bearer token makes the caller a member of some household, and AppDbContext would then refuse to
        // write the new person's rows into a different one. Registering is for people who are not signed in.
        if (current.IsAuthenticated)
            throw new ConflictException("You are already signed in. Sign out before creating another account.");

        var email = request.Email.Trim();
        if (await users.FindByEmailAsync(email) is not null)
            throw new AppValidationException("email", "An account with this email already exists.");

        var now = clock.UtcNow;
        HouseholdInvite? invite = null;
        if (!string.IsNullOrWhiteSpace(request.InviteCode))
        {
            var hash = InviteCodes.Hash(request.InviteCode);
            invite = await db.HouseholdInvites.IgnoreQueryFilters()
                .SingleOrDefaultAsync(i => i.CodeHash == hash && !i.IsDeleted && i.UsedByUserId == null && i.ExpiresAt > now, ct)
                ?? throw new AppValidationException("inviteCode", "This invite code is not valid or has expired.");
        }
        else if (await db.Households.AnyAsync(ct) && !authOptions.Value.AllowOpenRegistration)
        {
            throw new ForbiddenException("Registration needs an invite code from your household owner.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = new AppUser { UserName = email, Email = email, CreatedAt = now };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded) throw IdentityErrors(created);

        int householdId;
        MemberRole role;
        if (invite is not null)
        {
            // Claim the invite in ONE conditional statement: if two people register with the same code at the same
            // moment, only one UPDATE matches "still unused"; the other gets 0 rows and its whole transaction rolls back.
            var claimed = await db.HouseholdInvites.IgnoreQueryFilters()
                .Where(i => i.Id == invite.Id && i.UsedByUserId == null && !i.IsDeleted)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.UsedByUserId, user.Id)
                    .SetProperty(i => i.UsedAt, now), ct);
            if (claimed == 0)
                throw new AppValidationException("inviteCode", "This invite code is not valid or has expired.");

            householdId = invite.HouseholdId;
            role = MemberRole.Member;
        }
        else
        {
            var household = new HouseholdRow
            {
                Name = string.IsNullOrWhiteSpace(request.HouseholdName) ? $"{request.DisplayName.Trim()}'s household" : request.HouseholdName.Trim(),
                CreatedAt = now,
            };
            db.Households.Add(household);
            await db.SaveChangesAsync(ct);
            householdId = household.Id;
            role = MemberRole.Owner;
            db.HouseholdSettings.Add(new HouseholdSettings { HouseholdId = householdId, CreatedByUserId = user.Id });
            await categories.SeedAsync(householdId, user.Id, ct);
        }

        var member = new HouseholdMember
        {
            HouseholdId = householdId,
            CreatedByUserId = user.Id,
            UserId = user.Id,
            Role = role,
            DisplayName = request.DisplayName.Trim(),
            JoinedAt = now,
        };
        db.HouseholdMembers.Add(member);
        db.UserSettings.Add(new UserSettings { UserId = user.Id, UpdatedAt = now });

        var result = await IssueAsync(user, member, Guid.NewGuid(), ct);
        await tx.CommitAsync(ct);

        logger.LogInformation("User {UserId} registered into household {HouseholdId} as {Role}", user.Id, householdId, role);
        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim()) ?? throw new UnauthorizedException(BadCredentials);

        if (await users.IsLockedOutAsync(user))
            throw new UnauthorizedException("Too many failed sign-in attempts. Try again in 15 minutes.");

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            throw new UnauthorizedException(BadCredentials);
        }
        await users.ResetAccessFailedCountAsync(user);

        var member = await ActiveMemberAsync(user.Id, ct) ?? throw new UnauthorizedException("This account has been deactivated.");
        return await IssueAsync(user, member, Guid.NewGuid(), ct);
    }

    public async Task<AuthResult> RefreshAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(rawRefreshToken)) throw new UnauthorizedException("Not signed in.");

        var now = clock.UtcNow;
        var hash = tokens.Hash(rawRefreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct)
            ?? throw new UnauthorizedException("Not signed in.");

        if (stored.RevokedAt is { } revokedAt)
        {
            // Rotated (has a successor) a moment ago = a parallel tab. Revoked any other way, or longer ago = theft.
            if (stored.ReplacedByTokenHash is not null && now - revokedAt < JustRotatedWindow) JustRotated();
            await ReuseDetectedAsync(stored, ct);
        }
        if (stored.ExpiresAt <= now) throw new UnauthorizedException("Session expired. Please sign in again.");

        var user = await users.FindByIdAsync(stored.UserId);
        var member = user is null ? null : await ActiveMemberAsync(user.Id, ct);
        if (user is null || member is null)
        {
            await RevokeFamilyAsync(stored.UserId, stored.FamilyId, ct);
            throw new UnauthorizedException("This account has been deactivated.");
        }

        // Rotate atomically: only one request can turn this token from "live" to "rotated" (revoked + successor set, in
        // the same statement). Any other request with the same token matches 0 rows, gets no token, and retries.
        var successor = tokens.CreateRefreshToken();
        var rotated = await db.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.ReplacedByTokenHash, successor.Hash), ct);
        if (rotated == 0) JustRotated(); // lost the race to a request a moment ago

        return await IssueAsync(user, member, stored.FamilyId, ct, successor);
    }

    /// <summary>
    /// Two tabs of the same browser can refresh at the same instant with the same cookie. The loser must not look like
    /// a thief (that would sign the person out everywhere), so a token rotated in the last few seconds gets 409 "retry":
    /// no new token, nothing revoked, cookie kept — the browser retries once with the cookie the winner just set.
    /// A replay after this window is treated as theft.
    /// </summary>
    private static readonly TimeSpan JustRotatedWindow = TimeSpan.FromSeconds(10);

    private static void JustRotated() =>
        throw new ConflictException("This session was refreshed a moment ago. Retry.");

    /// <summary>An already-rotated token came back: someone else may hold this session. Kill the whole family (D2).</summary>
    private async Task ReuseDetectedAsync(RefreshToken stored, CancellationToken ct)
    {
        await RevokeFamilyAsync(stored.UserId, stored.FamilyId, ct);
        logger.LogWarning("Refresh token reuse for user {UserId}, family {FamilyId}; family revoked", stored.UserId, stored.FamilyId);
        throw new UnauthorizedException("Session expired. Please sign in again.");
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(rawRefreshToken)) return;
        var hash = tokens.Hash(rawRefreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is not null) await RevokeFamilyAsync(stored.UserId, stored.FamilyId, ct);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, string? rawRefreshToken, CancellationToken ct)
    {
        var userId = current.RequireUserId();
        var user = await users.FindByIdAsync(userId) ?? throw new UnauthorizedException("Not signed in.");

        var changed = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!changed.Succeeded)
        {
            if (changed.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
                throw new AppValidationException("currentPassword", "Current password is incorrect.");
            throw IdentityErrors(changed, field: "newPassword");
        }

        Guid? keepFamily = null;
        if (!string.IsNullOrEmpty(rawRefreshToken))
        {
            var hash = tokens.Hash(rawRefreshToken);
            keepFamily = await db.RefreshTokens.Where(t => t.TokenHash == hash && t.UserId == userId)
                .Select(t => (Guid?)t.FamilyId).SingleOrDefaultAsync(ct);
        }

        var now = clock.UtcNow;
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.FamilyId != keepFamily)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    /// <summary>Signs out every session of a user. Used when a member is deactivated.</summary>
    public static Task RevokeAllForUserAsync(AppDbContext db, string userId, DateTime now, CancellationToken ct) =>
        db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

    private Task<HouseholdMember?> ActiveMemberAsync(string userId, CancellationToken ct) =>
        db.HouseholdMembers.IgnoreQueryFilters()
            .SingleOrDefaultAsync(m => m.UserId == userId && m.IsActive && !m.IsDeleted, ct);

    private async Task RevokeFamilyAsync(string userId, Guid familyId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    private async Task<AuthResult> IssueAsync(AppUser user, HouseholdMember member, Guid familyId, CancellationToken ct, (string Raw, string Hash)? refresh = null)
    {
        var now = clock.UtcNow;
        var (access, accessExpires) = tokens.CreateAccessToken(user, member);
        var (raw, hash) = refresh ?? tokens.CreateRefreshToken();
        var refreshExpires = now.AddDays(jwtOptions.Value.RefreshTokenDays);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = hash,
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = refreshExpires,
        });
        await db.SaveChangesAsync(ct);

        // Housekeeping: drop this person's tokens that are past their expiry. Revoked-but-unexpired rows are kept on
        // purpose — they are what lets a replayed old token be recognised as reuse until it would have expired anyway.
        await db.RefreshTokens.Where(t => t.UserId == user.Id && t.ExpiresAt < now)
            .ExecuteDeleteAsync(ct);

        var householdName = await db.Households.Where(h => h.Id == member.HouseholdId).Select(h => h.Name).SingleAsync(ct);
        var me = new MeDto(user.Id, user.Email ?? "", member.DisplayName, member.HouseholdId, householdName, member.Role);
        return new AuthResult(new AuthResponse(access, accessExpires, me), raw, refreshExpires);
    }

    private static AppValidationException IdentityErrors(IdentityResult result, string field = "password")
    {
        var messages = result.Errors.Select(e => e.Description).ToArray();
        var key = result.Errors.Any(e => e.Code.Contains("Email", StringComparison.OrdinalIgnoreCase) || e.Code.Contains("UserName", StringComparison.OrdinalIgnoreCase))
            ? "email"
            : field;
        return new AppValidationException(new Dictionary<string, string[]> { [key] = messages });
    }
}
