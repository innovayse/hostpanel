using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionLicence;

/// <summary>Validates <see cref="ProvisionLicenceCommand"/>.</summary>
public sealed class ProvisionLicenceValidator : LocalizedValidator<ProvisionLicenceCommand>
{
    /// <summary>Initializes a new instance of the <see cref="ProvisionLicenceValidator"/> class.</summary>
    /// <param name="localizer">Localizes the messages.</param>
    public ProvisionLicenceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
