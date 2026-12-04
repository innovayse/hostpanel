using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Billing.Commands.DispatchAccountingEventsCron;

/// <summary>Validates <see cref="DispatchAccountingEventsCronCommand"/>: no rules; the command carries no input.</summary>
public sealed class DispatchAccountingEventsCronValidator : LocalizedValidator<DispatchAccountingEventsCronCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public DispatchAccountingEventsCronValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
