using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.CreateMyServerConsole;

/// <summary>Validates <see cref="CreateMyServerConsoleCommand"/> before it reaches the handler.</summary>
public sealed class CreateMyServerConsoleValidator : LocalizedValidator<CreateMyServerConsoleCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public CreateMyServerConsoleValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
