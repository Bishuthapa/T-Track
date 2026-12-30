using FluentValidation;
using TTrack.API.Modules.Categories.Dtos;

namespace TTrack.API.Modules.Categories.Validators;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.").MaximumLength(60).WithMessage("Use 60 characters or fewer.");
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Color).Matches(CategoryLook.Color).WithMessage(CategoryLook.BadColor);
        RuleFor(x => x.Icon).Matches(CategoryLook.Icon).WithMessage(CategoryLook.BadIcon);
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.").MaximumLength(60).WithMessage("Use 60 characters or fewer.");
        RuleFor(x => x.Color).Matches(CategoryLook.Color).WithMessage(CategoryLook.BadColor);
        RuleFor(x => x.Icon).Matches(CategoryLook.Icon).WithMessage(CategoryLook.BadIcon);
    }
}

/// <summary>Both end up in a style or class on screen, so only these shapes get in.</summary>
internal static class CategoryLook
{
    public const string Color = @"^#[0-9a-fA-F]{6}\z"; // \z: $ would let a final line break through
    public const string Icon = @"^pi-[a-z0-9-]{1,27}\z";
    public const string BadColor = "Pick a colour from the list.";
    public const string BadIcon = "Pick an icon from the list.";
}
