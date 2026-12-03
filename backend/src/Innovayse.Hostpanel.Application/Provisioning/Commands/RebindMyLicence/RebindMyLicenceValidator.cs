using FluentValidation;
using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebindMyLicence;

/// <summary>Validates <see cref="RebindMyLicenceCommand"/>.</summary>
public sealed class RebindMyLicenceValidator : LocalizedValidator<RebindMyLicenceCommand>
{
    /// <summary>Initializes a new instance of the <see cref="RebindMyLicenceValidator"/> class.</summary>
    /// <param name="localizer">Localizes the messages.</param>
    public RebindMyLicenceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);

        // The same validator the plugins use decides, so the host never forwards an address the vendor contract forbids.
        RuleFor(x => x.Binding)
            .NotEmpty()
            .MaximumLength(LicenceBinding.MaxHostnameLength)
            .Must(value => LicenceBinding.TryParse(value, out _))
            .WithErrorCode(HostpanelErrorCodes.LICENCE_BINDING_INVALID)
            .WithMessage(L["LicenceBindingInvalid"]);
    }
}
