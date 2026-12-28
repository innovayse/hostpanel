using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Orders.Queries.GetMyInvoicePayer;

/// <summary>Validates <see cref="GetMyInvoicePayerQuery"/> inputs before the handler executes.</summary>
public sealed class GetMyInvoicePayerValidator : LocalizedValidator<GetMyInvoicePayerQuery>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public GetMyInvoicePayerValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.InvoiceId).MustBePositiveId(L["InvoiceIdInvalid"]);
    }
}
