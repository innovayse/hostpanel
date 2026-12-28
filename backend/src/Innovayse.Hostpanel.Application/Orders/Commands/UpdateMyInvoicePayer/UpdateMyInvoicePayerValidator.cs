using FluentValidation;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Orders.Commands.UpdateMyInvoicePayer;

/// <summary>Validates <see cref="UpdateMyInvoicePayerCommand"/> before it reaches the handler.</summary>
public sealed class UpdateMyInvoicePayerValidator : LocalizedValidator<UpdateMyInvoicePayerCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    /// <param name="phones">Parses and validates phone numbers.</param>
    public UpdateMyInvoicePayerValidator(IStringLocalizer<ApplicationValidationMessages> localizer, IPhoneNumberNormalizer phones)
        : base(localizer)
    {
        RuleFor(x => x.InvoiceId).MustBePositiveId(L["InvoiceIdInvalid"]);
        RuleFor(x => x.Payer).NotNull().WithMessage(L["OrderPayerRequired"]).SetValidator(new ContactPersonValidator(localizer, phones));
    }
}
