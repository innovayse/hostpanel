namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>The currency a gateway charges instead of the payer's, and the rate it is converted at.</summary>
/// <param name="Code">ISO 4217 alpha code of the charge currency.</param>
/// <param name="Numeric">ISO 4217 numeric code of the charge currency, as plugins are told it.</param>
/// <param name="Decimals">How many decimals the panel shows for the charge currency.</param>
/// <param name="Rate">Charge-currency units per payer-currency unit.</param>
public sealed record GatewayChargeConversion(string Code, string Numeric, int Decimals, decimal Rate);
