using TTrack.API.Platform.Data;

namespace TTrack.API.Platform.Household.Entities;

public enum MemberRole
{
    Owner = 0,
    Member = 1,
}

public enum BudgetMonthMode
{
    AdMonth = 0,
    BsMonth = 1,
    FromDay = 2,
}

public enum CalendarDisplay
{
    Both = 0,
    AD = 1,
    BS = 2,
}

public enum ThemePreference
{
    System = 0,
    Light = 1,
    Dark = 2,
}

public enum ReportScope
{
    Household = 0,
    Me = 1,
}

/// <summary>The family. Root of all data; not itself a <see cref="HouseholdEntity"/>.</summary>
public class Household
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class HouseholdMember : HouseholdEntity
{
    public string UserId { get; set; } = "";
    public MemberRole Role { get; set; }
    public string DisplayName { get; set; } = "";
    public DateTime JoinedAt { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>One-time code a new family member registers with. Only the SHA-256 hash is stored.</summary>
public class HouseholdInvite : HouseholdEntity
{
    public string CodeHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public string? UsedByUserId { get; set; }
    public DateTime? UsedAt { get; set; }
}

public class HouseholdSettings : HouseholdEntity
{
    public string HomeCurrency { get; set; } = "NPR";
    public string TimeZone { get; set; } = "Asia/Kathmandu";
    public BudgetMonthMode BudgetMonthMode { get; set; } = BudgetMonthMode.AdMonth;
    public int? BudgetMonthStartDay { get; set; }
    public bool IncludeLoansInNetWorth { get; set; } = true;
}

/// <summary>One person's own preferences. Keyed by user, not household.</summary>
public class UserSettings
{
    public string UserId { get; set; } = "";
    public CalendarDisplay CalendarDisplay { get; set; } = CalendarDisplay.Both;
    public ThemePreference Theme { get; set; } = ThemePreference.System;
    public ReportScope DefaultReportScope { get; set; } = ReportScope.Household;
    public DateTime UpdatedAt { get; set; }
}
