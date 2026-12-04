using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.CancelServiceCertificate;

/// <summary>Validates <see cref="CancelServiceCertificateCommand"/>.</summary>
public sealed class CancelServiceCertificateValidator : LocalizedValidator<CancelServiceCertificateCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public CancelServiceCertificateValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
