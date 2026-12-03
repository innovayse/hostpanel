using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Billing.Commands.CheckPendingGatewayRefund;

/// <summary>Validates <see cref="CheckPendingGatewayRefundCommand"/> before it reaches the handler.</summary>
public sealed class CheckPendingGatewayRefundValidator : LocalizedValidator<CheckPendingGatewayRefundCommand>
{
    /// <summary>Initializes the validator with the localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public CheckPendingGatewayRefundValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.InvoiceId).MustBePositiveId(L["InvoiceIdInvalid"]);
        RuleFor(x => x.PendingRefundId).MustBePositiveId(L["PendingRefundIdInvalid"]);
    }
}
