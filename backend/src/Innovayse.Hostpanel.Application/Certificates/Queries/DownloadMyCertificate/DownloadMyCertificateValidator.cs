using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Queries.DownloadMyCertificate;

/// <summary>Validates <see cref="DownloadMyCertificateQuery"/>.</summary>
public sealed class DownloadMyCertificateValidator : LocalizedValidator<DownloadMyCertificateQuery>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public DownloadMyCertificateValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ServiceId).MustBePositiveId(L["ServiceIdInvalid"]);
    }
}
