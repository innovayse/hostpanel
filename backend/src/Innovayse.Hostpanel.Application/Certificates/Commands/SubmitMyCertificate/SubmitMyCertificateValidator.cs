using FluentValidation;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.SubmitMyCertificate;

/// <summary>Validates <see cref="SubmitMyCertificateCommand"/> before it reaches the handler: shapes only; the handler checks the CSR against the product.</summary>
public sealed class SubmitMyCertificateValidator : LocalizedValidator<SubmitMyCertificateCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public SubmitMyCertificateValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
        RuleFor(x => x.CsrPem).MustBeCsrText(L);
        RuleFor(x => x.Sans).MustBeNameList(L);
        RuleFor(x => x.DcvMethod).IsInEnum().WithMessage(L["CertificateDcvMethodInvalid"]);
        CertificateRequestRules.ApproverRules(this, x => x.DcvMethod, x => x.ApproverEmail, L);
        RuleFor(x => x.ApproverEmails).MustBeApproverMap(L);
        RuleFor(x => x.Organization).MustBeOrganization(L);
    }
}
