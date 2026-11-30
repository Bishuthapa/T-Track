using FluentValidation;
using TTrack.API.Platform.Household;

namespace TTrack.API.Platform.Auth;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Enter a valid email address.")
            .MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .MaximumLength(128);
        RuleFor(x => x.DisplayName).NotEmpty().WithMessage("Name is required.")
            .MaximumLength(60).WithMessage("Name must be 60 characters or fewer.");
        RuleFor(x => x.HouseholdName).MaximumLength(100).WithMessage("Household name must be 100 characters or fewer.");
        RuleFor(x => x.InviteCode)
            .Must(code => InviteCodes.Normalize(code!).Length == InviteCodes.Length)
            .When(x => !string.IsNullOrWhiteSpace(x.InviteCode))
            .WithMessage("Invite codes are 8 letters and numbers, like ABCD-2345.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.");
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Current password is required.");
        RuleFor(x => x.NewPassword).NotEmpty().WithMessage("New password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .MaximumLength(128)
            .NotEqual(x => x.CurrentPassword).WithMessage("New password must be different from the current one.");
    }
}
