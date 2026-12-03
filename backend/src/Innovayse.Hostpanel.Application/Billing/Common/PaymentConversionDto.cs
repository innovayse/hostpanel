namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>The currency a payment method charges instead of the payer's, for checkout to show the converted amount.</summary>
/// <param name="Currency">ISO 4217 alpha code of the charge currency.</param>
/// <param name="Rate">Charge-currency units per payer-currency unit at the panel's current rate.</param>
/// <param name="Decimals">How many decimals the charge currency is shown with.</param>
public sealed record PaymentConversionDto(string Currency, decimal Rate, int Decimals);
