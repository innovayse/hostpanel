using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ResetMyServerRootPassword;

/// <summary>Validates <see cref="ResetMyServerRootPasswordCommand"/> before it reaches the handler.</summary>
public sealed class ResetMyServerRootPasswordValidator : LocalizedValidator<ResetMyServerRootPasswordCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ResetMyServerRootPasswordValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
