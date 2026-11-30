using FluentValidation;
using TTrack.API.Platform.Household.Entities;

namespace TTrack.API.Platform.Household;

public sealed class RenameHouseholdRequestValidator : AbstractValidator<RenameHouseholdRequest>
{
    public RenameHouseholdRequestValidator() =>
        RuleFor(x => x.Name).NotEmpty().WithMessage("Household name is required.")
            .MaximumLength(100).WithMessage("Household name must be 100 characters or fewer.");
}

public sealed class HouseholdSettingsDtoValidator : AbstractValidator<HouseholdSettingsDto>
{
    public HouseholdSettingsDtoValidator()
    {
        RuleFor(x => x.HomeCurrency).NotEmpty().Matches("^[A-Z]{3}$").WithMessage("Use a 3-letter currency code, like NPR.");
        RuleFor(x => x.TimeZone).NotEmpty()
            .Must(tz => TimeZoneInfo.TryFindSystemTimeZoneById(tz, out _)).WithMessage("Unknown time zone.");
        RuleFor(x => x.BudgetMonthMode).IsInEnum();
        RuleFor(x => x.BudgetMonthStartDay)
            .NotNull().WithMessage("Pick the day your budget month starts.")
            .InclusiveBetween(1, 28).WithMessage("Start day must be 1 to 28 so every month has it.")
            .When(x => x.BudgetMonthMode == BudgetMonthMode.FromDay);
        RuleFor(x => x.BudgetMonthStartDay).Null().WithMessage("Start day only applies to 'From a day of the month'.")
            .When(x => x.BudgetMonthMode != BudgetMonthMode.FromDay);
    }
}

public sealed class UpdateMemberRequestValidator : AbstractValidator<UpdateMemberRequest>
{
    public UpdateMemberRequestValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(60).When(x => x.DisplayName is not null)
            .WithMessage("Name must be 1 to 60 characters.");
        RuleFor(x => x.Role).IsInEnum().When(x => x.Role is not null);
    }
}

public sealed class UserSettingsDtoValidator : AbstractValidator<UserSettingsDto>
{
    public UserSettingsDtoValidator()
    {
        RuleFor(x => x.CalendarDisplay).IsInEnum();
        RuleFor(x => x.Theme).IsInEnum();
        RuleFor(x => x.DefaultReportScope).IsInEnum();
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator() =>
        RuleFor(x => x.DisplayName).NotEmpty().WithMessage("Name is required.")
            .MaximumLength(60).WithMessage("Name must be 60 characters or fewer.");
}
