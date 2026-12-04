using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.RevokeServiceCertificate;

/// <summary>Validates <see cref="RevokeServiceCertificateCommand"/>: a positive id and an explicit confirmation.</summary>
public sealed class RevokeServiceCertificateValidator : LocalizedValidator<RevokeServiceCertificateCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RevokeServiceCertificateValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
        RuleFor(x => x.Confirm).Equal(true).WithMessage(L["CertificateRevokeConfirmationRequired"]);
    }
}
