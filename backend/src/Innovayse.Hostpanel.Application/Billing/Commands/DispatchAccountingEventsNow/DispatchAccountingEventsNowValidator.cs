using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Billing.Commands.DispatchAccountingEventsNow;

/// <summary>Validates <see cref="DispatchAccountingEventsNowCommand"/>: no rules; the command carries no input.</summary>
public sealed class DispatchAccountingEventsNowValidator : LocalizedValidator<DispatchAccountingEventsNowCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public DispatchAccountingEventsNowValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
