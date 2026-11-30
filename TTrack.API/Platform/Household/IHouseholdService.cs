using TTrack.API.Platform.Auth;

namespace TTrack.API.Platform.Household;

public interface IHouseholdService
{
    Task<HouseholdDto> GetAsync(CancellationToken ct);
    Task<HouseholdDto> RenameAsync(RenameHouseholdRequest request, CancellationToken ct);
    Task<HouseholdSettingsDto> GetSettingsAsync(CancellationToken ct);
    Task<HouseholdSettingsDto> UpdateSettingsAsync(HouseholdSettingsDto request, CancellationToken ct);
    Task<CreatedInviteDto> CreateInviteAsync(CancellationToken ct);
    Task<IReadOnlyList<InviteDto>> ListInvitesAsync(CancellationToken ct);
    Task CancelInviteAsync(int id, CancellationToken ct);
    Task<MemberDto> UpdateMemberAsync(string userId, UpdateMemberRequest request, CancellationToken ct);

    Task<MeDto> GetMeAsync(CancellationToken ct);
    Task<MeDto> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken ct);
    Task<UserSettingsDto> GetMySettingsAsync(CancellationToken ct);
    Task<UserSettingsDto> UpdateMySettingsAsync(UserSettingsDto request, CancellationToken ct);
}
