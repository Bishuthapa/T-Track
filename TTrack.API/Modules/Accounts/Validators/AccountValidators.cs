using FluentValidation;
using TTrack.API.Modules.Accounts.Dtos;
using TTrack.API.Platform;

namespace TTrack.API.Modules.Accounts.Validators;

public sealed class SaveAccountRequestValidator : AbstractValidator<SaveAccountRequest>
{
    public SaveAccountRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.")
            .MaximumLength(100).WithMessage("Name must be 100 characters or fewer.");
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Visibility).IsInEnum();
        RuleFor(x => x.Institution).MaximumLength(100).WithMessage("Use 100 characters or fewer.");
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Z]{3}$").WithMessage("Use a 3-letter currency code, like NPR.");
        RuleFor(x => x.OpeningBalance).InclusiveBetween(-Money.Max, Money.Max).WithMessage("That balance is too large.");
        RuleFor(x => x.OpeningDate).NotEmpty().WithMessage("Opening date is required.");
    }
}
