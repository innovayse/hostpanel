using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>Turns the failure reason a payment plugin reports into the host's own <see cref="GatewayFailureReason"/>.</summary>
public static class PaymentFailureReasonExtensions
{
    /// <summary>
    /// Maps a plugin's <see cref="PaymentFailureReason"/> to the host's reason. A value the host does not know (a plugin
    /// built on a newer SDK, or a cast integer) reads as <see cref="GatewayFailureReason.Declined"/>, so the client is still
    /// told the payment was declined and nothing the plugin sent is shown as is.
    /// </summary>
    /// <param name="reason">The reason the plugin reported, or null when it reported none.</param>
    /// <returns>The host's reason, or null when the plugin reported none.</returns>
    public static GatewayFailureReason? ToHostReason(this PaymentFailureReason? reason) => reason switch
    {
        null => null,
        PaymentFailureReason.Declined => GatewayFailureReason.Declined,
        PaymentFailureReason.InsufficientFunds => GatewayFailureReason.InsufficientFunds,
        PaymentFailureReason.ExpiredPaymentMethod => GatewayFailureReason.ExpiredPaymentMethod,
        PaymentFailureReason.InvalidPaymentDetails => GatewayFailureReason.InvalidPaymentDetails,
        PaymentFailureReason.AuthenticationFailed => GatewayFailureReason.AuthenticationFailed,
        PaymentFailureReason.FraudSuspected => GatewayFailureReason.FraudSuspected,
        PaymentFailureReason.LimitExceeded => GatewayFailureReason.LimitExceeded,
        PaymentFailureReason.PaymentMethodNotSupported => GatewayFailureReason.PaymentMethodNotSupported,
        PaymentFailureReason.PaymentMethodBlocked => GatewayFailureReason.PaymentMethodBlocked,
        PaymentFailureReason.ProcessingError => GatewayFailureReason.ProcessingError,
        _ => GatewayFailureReason.Declined,
    };
}
