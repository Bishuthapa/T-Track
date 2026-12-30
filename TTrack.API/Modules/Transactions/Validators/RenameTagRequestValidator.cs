using FluentValidation;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;

namespace TTrack.API.Modules.Transactions.Validators;

public sealed class RenameTagRequestValidator : AbstractValidator<RenameTagRequest>
{
    public RenameTagRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Pick a tag.");
        RuleFor(x => x.NewName).Cascade(CascadeMode.Stop)
            .Must(n => TransactionTag.Clean([n]).Count == 1).WithMessage("Use one word, without spaces or commas.")
            .Must(n => TransactionTag.Clean([n])[0].Length <= TransactionTag.MaxLength)
            .WithMessage($"Keep each tag to {TransactionTag.MaxLength} characters or fewer.");
    }
}
