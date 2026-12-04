using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.RefreshServiceCertificate;

/// <summary>Validates <see cref="RefreshServiceCertificateCommand"/>.</summary>
public sealed class RefreshServiceCertificateValidator : LocalizedValidator<RefreshServiceCertificateCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RefreshServiceCertificateValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
