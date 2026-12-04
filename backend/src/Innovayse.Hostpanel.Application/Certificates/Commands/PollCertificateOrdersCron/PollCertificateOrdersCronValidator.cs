using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.PollCertificateOrdersCron;

/// <summary>Validates <see cref="PollCertificateOrdersCronCommand"/>: no rules; the command carries no input.</summary>
public sealed class PollCertificateOrdersCronValidator : LocalizedValidator<PollCertificateOrdersCronCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public PollCertificateOrdersCronValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
