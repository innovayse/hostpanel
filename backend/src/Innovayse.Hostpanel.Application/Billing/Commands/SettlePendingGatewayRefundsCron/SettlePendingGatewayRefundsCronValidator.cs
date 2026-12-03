using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Billing.Commands.SettlePendingGatewayRefundsCron;

/// <summary>
///     Validates <see cref="SettlePendingGatewayRefundsCronCommand"/>. The command is a marker with no input, so there is
///     no rule to declare; the validator exists so every use case has one.
/// </summary>
public sealed class SettlePendingGatewayRefundsCronValidator : LocalizedValidator<SettlePendingGatewayRefundsCronCommand>
{
    /// <summary>
    ///     Initializes validator with localization service.
    /// </summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public SettlePendingGatewayRefundsCronValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
