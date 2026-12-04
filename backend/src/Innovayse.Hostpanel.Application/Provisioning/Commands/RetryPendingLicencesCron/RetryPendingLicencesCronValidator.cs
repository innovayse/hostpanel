using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RetryPendingLicencesCron;

/// <summary>Validates <see cref="RetryPendingLicencesCronCommand"/>: it carries nothing to check.</summary>
public sealed class RetryPendingLicencesCronValidator : LocalizedValidator<RetryPendingLicencesCronCommand>
{
    /// <summary>Initializes a new instance of the <see cref="RetryPendingLicencesCronValidator"/> class.</summary>
    /// <param name="localizer">Localizes the messages.</param>
    public RetryPendingLicencesCronValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
