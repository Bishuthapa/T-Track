using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TTrack.API.Platform.Auth;

namespace TTrack.API.Platform.Household;

[ApiController]
[Authorize]
[Route("api/v1/household")]
public sealed class HouseholdController(IHouseholdService households) : ControllerBase
{
    [HttpGet]
    public Task<HouseholdDto> Get(CancellationToken ct) => households.GetAsync(ct);

    [HttpPut]
    public Task<HouseholdDto> Rename(RenameHouseholdRequest request, CancellationToken ct) => households.RenameAsync(request, ct);

    [HttpGet("settings")]
    public Task<HouseholdSettingsDto> GetSettings(CancellationToken ct) => households.GetSettingsAsync(ct);

    [HttpPut("settings")]
    public Task<HouseholdSettingsDto> UpdateSettings(HouseholdSettingsDto request, CancellationToken ct) =>
        households.UpdateSettingsAsync(request, ct);

    [HttpGet("invites")]
    public Task<IReadOnlyList<InviteDto>> ListInvites(CancellationToken ct) => households.ListInvitesAsync(ct);

    [HttpPost("invites")]
    public async Task<ActionResult<CreatedInviteDto>> CreateInvite(CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await households.CreateInviteAsync(ct));

    [HttpDelete("invites/{id:int}")]
    public async Task<IActionResult> CancelInvite(int id, CancellationToken ct)
    {
        await households.CancelInviteAsync(id, ct);
        return NoContent();
    }

    [HttpPut("members/{userId}")]
    public Task<MemberDto> UpdateMember(string userId, UpdateMemberRequest request, CancellationToken ct) =>
        households.UpdateMemberAsync(userId, request, ct);
}

[ApiController]
[Authorize]
[Route("api/v1/me")]
public sealed class MeController(IHouseholdService households) : ControllerBase
{
    [HttpGet]
    public Task<MeDto> Get(CancellationToken ct) => households.GetMeAsync(ct);

    [HttpPut]
    public Task<MeDto> UpdateProfile(UpdateProfileRequest request, CancellationToken ct) => households.UpdateProfileAsync(request, ct);

    [HttpGet("settings")]
    public Task<UserSettingsDto> GetSettings(CancellationToken ct) => households.GetMySettingsAsync(ct);

    [HttpPut("settings")]
    public Task<UserSettingsDto> UpdateSettings(UserSettingsDto request, CancellationToken ct) =>
        households.UpdateMySettingsAsync(request, ct);
}
