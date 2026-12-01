using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RunMyServerPowerAction;

/// <summary>Validates <see cref="RunMyServerPowerActionCommand"/> before it reaches the handler.</summary>
public sealed class RunMyServerPowerActionValidator : LocalizedValidator<RunMyServerPowerActionCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RunMyServerPowerActionValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
        RuleFor(x => x.Action).IsInEnum().WithMessage(L["ServerActionInvalid"]);
    }
}
