using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Domain.Products;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebuildMyServer;

/// <summary>Validates <see cref="RebuildMyServerCommand"/> before it reaches the handler.</summary>
public sealed class RebuildMyServerValidator : LocalizedValidator<RebuildMyServerCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RebuildMyServerValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
        RuleFor(x => x.ImageId)
            .NotEmpty().WithMessage(L["ServerImageIdInvalid"])
            .MaximumLength(Product.ImageIdMaxLength).WithMessage(L["ServerImageIdInvalid"]);
    }
}
