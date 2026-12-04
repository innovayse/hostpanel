using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Billing.Queries.ListFailedAccountingEvents;

/// <summary>Validates <see cref="ListFailedAccountingEventsQuery"/>: the page, page size and search every list shares.</summary>
public sealed class ListFailedAccountingEventsValidator : ListQueryValidator<ListFailedAccountingEventsQuery>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ListFailedAccountingEventsValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
