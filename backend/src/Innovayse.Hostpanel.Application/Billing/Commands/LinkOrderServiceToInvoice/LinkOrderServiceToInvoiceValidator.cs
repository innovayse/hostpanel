using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Billing.Commands.LinkOrderServiceToInvoice;

/// <summary>Validates <see cref="LinkOrderServiceToInvoiceCommand"/>.</summary>
public sealed class LinkOrderServiceToInvoiceValidator : LocalizedValidator<LinkOrderServiceToInvoiceCommand>
{
    /// <summary>Initializes the validator with the localized messages.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public LinkOrderServiceToInvoiceValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.InvoiceId).MustBePositiveId(L["InvoiceIdInvalid"]);
    }
}
