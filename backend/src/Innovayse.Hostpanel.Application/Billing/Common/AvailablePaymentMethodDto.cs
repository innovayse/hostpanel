namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// One payment method offered at checkout.
/// </summary>
/// <param name="Module">Module id the checkout sends back as the order's payment method.</param>
/// <param name="DisplayName">Label the payer sees; serialized as <c>displayName</c>.</param>
/// <param name="SupportsStoredCredentials">
/// Whether the module can keep the payment method a payer pays with for later charges, so checkout may offer to save it;
/// serialized as <c>supportsStoredCredentials</c>. Always <see langword="false"/> for a built-in method.
/// </param>
/// <param name="Conversion">
/// Set when the gateway cannot charge the payer's currency and charges another the panel offers instead, converted at the
/// panel's rate; serialized as <c>conversion</c>. <see langword="null"/> when the gateway charges the payer's own currency.
/// The rate is indicative: the payment locks the rate of the moment it starts.
/// </param>
public sealed record AvailablePaymentMethodDto(
    string Module, string DisplayName, bool SupportsStoredCredentials, PaymentConversionDto? Conversion = null);

/// <summary>The currency a payment method charges instead of the payer's, for checkout to show the converted amount.</summary>
/// <param name="Currency">ISO 4217 alpha code of the charge currency.</param>
/// <param name="Rate">Charge-currency units per payer-currency unit at the panel's current rate.</param>
/// <param name="Decimals">How many decimals the charge currency is shown with.</param>
public sealed record PaymentConversionDto(string Currency, decimal Rate, int Decimals);
