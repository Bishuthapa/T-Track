using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Platform.Household;

public sealed record MemberDto(string UserId, string DisplayName, string Email, MemberRole Role, bool IsActive, DateTime JoinedAt);

public sealed record HouseholdDto(int Id, string Name, IReadOnlyList<MemberDto> Members);

public sealed record RenameHouseholdRequest(string Name);

public sealed record HouseholdSettingsDto(
    string HomeCurrency,
    string TimeZone,
    BudgetMonthMode BudgetMonthMode,
    int? BudgetMonthStartDay,
    bool IncludeLoansInNetWorth);

/// <summary>Returned once, at creation. The plain code is never stored and can't be shown again.</summary>
public sealed record CreatedInviteDto(int Id, string Code, DateTime ExpiresAt);

public sealed record InviteDto(int Id, DateTime CreatedAt, DateTime ExpiresAt);

/// <summary>Owner edits a member. Null = leave unchanged.</summary>
public sealed record UpdateMemberRequest(string? DisplayName, MemberRole? Role, bool? IsActive);

public sealed record UserSettingsDto(CalendarDisplay CalendarDisplay, ThemePreference Theme, ReportScope DefaultReportScope);

public sealed record UpdateProfileRequest(string DisplayName);
