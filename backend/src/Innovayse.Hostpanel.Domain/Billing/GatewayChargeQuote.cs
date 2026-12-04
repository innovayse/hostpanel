using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing;

/// <summary>
/// The exchange rate snapshot locked when a gateway payment session is opened in a currency other than the invoice's.
/// A gateway that cannot charge the invoice currency is asked for the invoice amount converted into a currency it can
/// charge, at the panel's rate of that moment; this row keeps exactly what was quoted, so the settlement verifies the
/// gateway's amount against the quote and records the payment in the invoice currency at the same rate, whatever the
/// panel's rates became in between. Stored in the <c>GatewayChargeQuotes</c> table, one row per gateway session.
/// </summary>
/// <remarks>
/// The charge amount is rounded <em>up</em> to the charge currency's minor unit, so the money taken always covers the
/// invoice amount at the locked rate; a payment of exactly the quoted amount pays exactly the invoice amount quoted.
/// </remarks>
public sealed class GatewayChargeQuote : BaseEntity, IAggregateRoot
{
    /// <summary>The longest module id or gateway session id the table holds, in characters (the invoice's session column width).</summary>
    public const int MaxLength = 255;

    /// <summary>The width of an ISO 4217 numeric code.</summary>
    public const int NumericLength = 3;

    /// <summary>The decimal places the rate is stored with (the <c>numeric(28,12)</c> column); the rate is rounded to them when locked.</summary>
    public const int RateScale = 12;

    /// <summary>Gets the invoice the session pays.</summary>
    public int InvoiceId { get; private set; }

    /// <summary>Gets the payment plugin id the session was opened with.</summary>
    public string GatewayModuleId { get; private set; } = string.Empty;

    /// <summary>Gets the gateway's id of the session the quote belongs to.</summary>
    public string GatewayOrderId { get; private set; } = string.Empty;

    /// <summary>Gets the ISO 4217 alpha code of the invoice.</summary>
    public string InvoiceCurrency { get; private set; } = string.Empty;

    /// <summary>Gets the invoice amount the quote converts, in the invoice currency's minor units.</summary>
    public long InvoiceAmountMinor { get; private set; }

    /// <summary>Gets the ISO 4217 alpha code of the currency the gateway charges.</summary>
    public string ChargeCurrency { get; private set; } = string.Empty;

    /// <summary>Gets the ISO 4217 numeric code of the currency the gateway charges, as the gateway reports it.</summary>
    public string ChargeCurrencyNumeric { get; private set; } = string.Empty;

    /// <summary>Gets the amount the gateway was asked to charge, in the charge currency's minor units.</summary>
    public long ChargeAmountMinor { get; private set; }

    /// <summary>Gets the locked rate: how many units of the charge currency one unit of the invoice currency is worth.</summary>
    public decimal Rate { get; private set; }

    /// <summary>Gets when the rate was locked (UTC).</summary>
    public DateTimeOffset QuotedAt { get; private set; }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private GatewayChargeQuote() { }

    /// <summary>
    /// The amount a gateway is asked to charge for an invoice amount at a rate: converted and rounded up to the charge
    /// currency's minor unit, so it never falls short of the invoice amount.
    /// </summary>
    /// <param name="invoiceAmount">The invoice amount in major units; must be positive.</param>
    /// <param name="invoiceCurrency">The invoice's ISO 4217 alpha code.</param>
    /// <param name="chargeCurrency">The charge currency's ISO 4217 alpha code.</param>
    /// <param name="rate">Charge-currency units per invoice-currency unit; must be positive.</param>
    /// <returns>The charge amount in the charge currency's minor units.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount or the rate is not positive.</exception>
    public static long ChargeMinorFor(decimal invoiceAmount, string invoiceCurrency, string chargeCurrency, decimal rate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(invoiceAmount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);
        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceCurrency);

        // The invoice amount is first taken as the invoice currency can really be charged, then converted and rounded up.
        var exact = CurrencyCode.RoundToMinorUnits(invoiceAmount, invoiceCurrency) * rate * CurrencyCode.MinorUnitScale(chargeCurrency);
        return (long)decimal.Ceiling(exact);
    }

    /// <summary>Locks the quote of a session the gateway registered.</summary>
    /// <param name="invoiceId">The invoice the session pays.</param>
    /// <param name="gatewayModuleId">The payment plugin id.</param>
    /// <param name="gatewayOrderId">The gateway's session id.</param>
    /// <param name="invoiceCurrency">The invoice's ISO 4217 alpha code.</param>
    /// <param name="invoiceAmount">The invoice amount converted, in major units.</param>
    /// <param name="chargeCurrency">The charge currency's ISO 4217 alpha code.</param>
    /// <param name="chargeCurrencyNumeric">The charge currency's ISO 4217 numeric code.</param>
    /// <param name="rate">Charge-currency units per invoice-currency unit.</param>
    /// <param name="now">The moment the rate is locked (UTC).</param>
    /// <returns>A new, unsaved quote.</returns>
    /// <exception cref="ArgumentException">A text argument is empty, too long, or both currencies are the same.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount or the rate is not positive.</exception>
    public static GatewayChargeQuote Lock(
        int invoiceId,
        string gatewayModuleId,
        string gatewayOrderId,
        string invoiceCurrency,
        decimal invoiceAmount,
        string chargeCurrency,
        string chargeCurrencyNumeric,
        decimal rate,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayModuleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(chargeCurrencyNumeric);
        if (gatewayModuleId.Length > MaxLength || gatewayOrderId.Length > MaxLength)
        {
            throw new ArgumentException($"A module or session id is at most {MaxLength} characters.", nameof(gatewayOrderId));
        }

        var from = CurrencyCode.Normalise(invoiceCurrency);
        var to = CurrencyCode.Normalise(chargeCurrency);
        if (string.Equals(from, to, StringComparison.Ordinal))
        {
            throw new ArgumentException("A quote converts between two different currencies.", nameof(chargeCurrency));
        }

        // Rounded to the stored scale first, so the charge is computed from exactly the rate the row keeps and a settlement
        // that re-reads the quote converts with the same rate the charge was computed with.
        var lockedRate = decimal.Round(rate, RateScale, MidpointRounding.AwayFromZero);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lockedRate, nameof(rate));

        return new GatewayChargeQuote
        {
            InvoiceId = invoiceId,
            GatewayModuleId = gatewayModuleId,
            GatewayOrderId = gatewayOrderId,
            InvoiceCurrency = from,
            InvoiceAmountMinor = CurrencyCode.ToMinorUnits(invoiceAmount, from),
            ChargeCurrency = to,
            ChargeCurrencyNumeric = chargeCurrencyNumeric,
            ChargeAmountMinor = ChargeMinorFor(invoiceAmount, from, to, lockedRate),
            Rate = lockedRate,
            QuotedAt = now,
        };
    }

    /// <summary>Whether a gateway-reported currency is the quoted charge currency (ISO 4217 numeric, leading zeros ignored).</summary>
    /// <param name="reportedNumeric">The numeric code the gateway reported.</param>
    /// <returns><see langword="true"/> when it is the charge currency.</returns>
    public bool IsChargeCurrency(string reportedNumeric) =>
        int.TryParse(reportedNumeric, out var reported)
        && int.TryParse(ChargeCurrencyNumeric, out var expected)
        && reported == expected;

    /// <summary>
    /// What a gateway amount in the charge currency is worth in the invoice currency at the locked rate. The quoted charge
    /// is worth exactly the quoted invoice amount; anything above it is converted and rounded down, so the client is never
    /// credited more than was taken, and anything below it is worth less than the quoted invoice amount.
    /// </summary>
    /// <param name="paidChargeMinor">The amount the gateway took, in the charge currency's minor units.</param>
    /// <returns>The amount in the invoice currency's minor units.</returns>
    public long ToInvoiceMinor(long paidChargeMinor)
    {
        if (paidChargeMinor >= ChargeAmountMinor)
        {
            return InvoiceAmountMinor + ConvertDown(paidChargeMinor - ChargeAmountMinor);
        }

        // Short of the quote: never reaches the quoted invoice amount, so it can never settle the invoice.
        return Math.Min(ConvertDown(paidChargeMinor), InvoiceAmountMinor - 1);
    }

    /// <summary>
    /// The part of the charge that an invoice-currency amount refunds: proportional to the quote
    /// (<see cref="ChargeAmountMinor"/> / <see cref="InvoiceAmountMinor"/>), rounded down so a refund never sends back more
    /// than its share, and never more than the whole charge.
    /// </summary>
    /// <param name="invoiceMinor">The amount in the invoice currency's minor units; must not be negative.</param>
    /// <returns>The amount in the charge currency's minor units.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount is negative.</exception>
    public long ToChargeMinor(long invoiceMinor)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(invoiceMinor);
        if (invoiceMinor >= InvoiceAmountMinor)
        {
            return ChargeAmountMinor;
        }

        return Math.Min((long)decimal.Floor((decimal)invoiceMinor * ChargeAmountMinor / InvoiceAmountMinor), ChargeAmountMinor);
    }

    /// <summary>Converts a charge-currency minor amount into invoice-currency minor units at the locked rate, rounded down.</summary>
    /// <param name="chargeMinor">The amount in the charge currency's minor units.</param>
    /// <returns>The amount in the invoice currency's minor units.</returns>
    private long ConvertDown(long chargeMinor)
    {
        var major = chargeMinor / CurrencyCode.MinorUnitScale(ChargeCurrency) / Rate;
        return (long)decimal.Floor(major * CurrencyCode.MinorUnitScale(InvoiceCurrency));
    }
}
