using FluentValidation;
using TTrack.API.Modules.Transactions.Dtos;
using TTrack.API.Modules.Transactions.Entities;
using TTrack.API.Platform;

namespace TTrack.API.Modules.Transactions.Validators;

/// <summary>Shape only. Rules that need the database (visibility, dates, currencies, category kind) are in TransactionService.</summary>
public sealed class SaveTransactionRequestValidator : AbstractValidator<SaveTransactionRequest>
{
    public SaveTransactionRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Date).NotEmpty().WithMessage("Date is required.");
        RuleFor(x => x.Amount).Must(BePositive).WithMessage("Enter an amount above zero.")
            .LessThanOrEqualTo(Money.Max).WithMessage("That amount is too large.");
        RuleFor(x => x.AccountId).GreaterThan(0).WithMessage("Pick an account.");
        RuleFor(x => x.Payee).MaximumLength(100).WithMessage("Use 100 characters or fewer.");
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("Use 500 characters or fewer.");

        RuleFor(x => x.Tags).Must(t => TransactionTag.Clean(t).Count <= TransactionTag.MaxPerEntry)
            .WithMessage($"Use at most {TransactionTag.MaxPerEntry} tags.")
            .Must(t => TransactionTag.Clean(t).All(n => n.Length <= TransactionTag.MaxLength))
            .WithMessage($"Keep each tag to {TransactionTag.MaxLength} characters or fewer.");

        When(x => x.Type == TransactionType.Transfer, () =>
        {
            RuleFor(x => x.ToAccountId).NotNull().WithMessage("Pick the account the money goes to.")
                .NotEqual(x => x.AccountId).WithMessage("Pick two different accounts.");
            RuleFor(x => x.ToAmount).Must(v => BePositive(v!.Value)).When(x => x.ToAmount is not null, ApplyConditionTo.CurrentValidator)
                .WithMessage("Enter an amount above zero.")
                .LessThanOrEqualTo(Money.Max).WithMessage("That amount is too large.");
            RuleFor(x => x.FeeAmount).GreaterThanOrEqualTo(0).WithMessage("The fee can't be negative.")
                .LessThanOrEqualTo(Money.Max).WithMessage("That amount is too large.");
        });
        RuleFor(x => x.CategoryId).NotNull().WithMessage("Pick a category.")
            .When(x => x.Type is TransactionType.Income or TransactionType.Expense);
        RuleFor(x => x.AdjustmentDirection).NotNull().WithMessage("Choose whether the balance goes up or down.").IsInEnum()
            .When(x => x.Type == TransactionType.Adjustment);
    }

    /// <summary>Checked after rounding: 0.004 would be saved as 0.00. Rounding is skipped above Max, where the next rule answers.</summary>
    private static bool BePositive(decimal value) => value > Money.Max || Money.Round(value) > 0;
}
