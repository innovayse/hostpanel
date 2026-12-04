using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Billing.Commands.RetryAccountingEvent;

/// <summary>Validates <see cref="RetryAccountingEventCommand"/>.</summary>
public sealed class RetryAccountingEventValidator : LocalizedValidator<RetryAccountingEventCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RetryAccountingEventValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.RecordId).MustBePositiveId(L["AccountingEventIdInvalid"]);
    }
}
