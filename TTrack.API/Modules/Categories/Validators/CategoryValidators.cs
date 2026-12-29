using FluentValidation;
using TTrack.API.Modules.Categories.Dtos;

namespace TTrack.API.Modules.Categories.Validators;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.").MaximumLength(60).WithMessage("Use 60 characters or fewer.");
        RuleFor(x => x.Kind).IsInEnum();
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator() =>
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.").MaximumLength(60).WithMessage("Use 60 characters or fewer.");
}
