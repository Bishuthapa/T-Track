using FluentValidation;
using TTrack.API.Modules.Budgets.Dtos;

namespace TTrack.API.Modules.Budgets.Validators;

public sealed class SaveBudgetRequestValidator : AbstractValidator<SaveBudgetRequest>
{
    private const decimal Max = 1_000_000_000m;

    public SaveBudgetRequestValidator()
    {
        RuleFor(x => x.Cap).InclusiveBetween(0.01m, Max).WithMessage("Enter a cap above zero, or leave it empty.");
        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop).NotNull()
            .Must(lines => lines is null || lines.All(l => l is not null)).WithMessage("A line is empty.")
            .Must(lines => lines is null || lines.Count <= 100).WithMessage("Use 100 categories or fewer.")
            .Must(lines => lines is null || lines.All(l => l.Limit is >= 0.01m and <= Max)).WithMessage("Every limit must be above zero.")
            .Must(lines => lines is null || lines.Select(l => l.CategoryId).Distinct().Count() == lines.Count).WithMessage("A category is listed twice.");
    }
}
