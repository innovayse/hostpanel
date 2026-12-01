using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebuildMyServer;

/// <summary>Validates <see cref="RebuildMyServerCommand"/> before it reaches the handler.</summary>
public sealed class RebuildMyServerValidator : LocalizedValidator<RebuildMyServerCommand>
{
    /// <summary>The longest image id accepted: far above any platform's, so only garbage is refused.</summary>
    private const int MaxImageIdLength = 200;

    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RebuildMyServerValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
        RuleFor(x => x.ImageId)
            .NotEmpty().WithMessage(L["ServerImageIdInvalid"])
            .MaximumLength(MaxImageIdLength).WithMessage(L["ServerImageIdInvalid"]);
    }
}
