using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.ActivateCertificateService;

/// <summary>Validates <see cref="ActivateCertificateServiceCommand"/>; the product code and group are checked by the handler, which answers codes for them.</summary>
public sealed class ActivateCertificateServiceValidator : LocalizedValidator<ActivateCertificateServiceCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ActivateCertificateServiceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
