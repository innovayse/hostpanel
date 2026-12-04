namespace Innovayse.Hostpanel.Domain.Billing.Enums;

/// <summary>
/// Why a hosted-gateway payment attempt was not taken, as the payment plugin reported it. It is a fixed list that is the
/// same for every gateway: a plugin maps its gateway's own codes to it, so no gateway text is stored or shown to the client.
/// The client sees a sentence in their own language for the value. Stored by name.
/// </summary>
public enum GatewayFailureReason
{
    /// <summary>Declined for a reason the gateway did not specify or that fits no other value.</summary>
    Declined = 1,

    /// <summary>The payment method has too little funds or credit for the amount.</summary>
    InsufficientFunds = 2,

    /// <summary>The card or payment method has expired.</summary>
    ExpiredPaymentMethod = 3,

    /// <summary>The card number, security code or other payment details were rejected as incorrect.</summary>
    InvalidPaymentDetails = 4,

    /// <summary>The payer did not complete, or failed, the issuer's authentication step.</summary>
    AuthenticationFailed = 5,

    /// <summary>The payment was blocked by a fraud or risk check.</summary>
    FraudSuspected = 6,

    /// <summary>A spending, frequency or amount limit was reached.</summary>
    LimitExceeded = 7,

    /// <summary>The payment method, card type or currency is not supported for this payment.</summary>
    PaymentMethodNotSupported = 8,

    /// <summary>The payment method is blocked, lost, stolen or closed.</summary>
    PaymentMethodBlocked = 9,

    /// <summary>A technical error at the gateway or the issuer; a retry may succeed.</summary>
    ProcessingError = 10,
}
