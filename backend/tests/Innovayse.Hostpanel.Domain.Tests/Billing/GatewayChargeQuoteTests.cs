using Innovayse.Hostpanel.Domain.Billing;

namespace Innovayse.Hostpanel.Domain.Tests.Billing;

/// <summary>
/// The <see cref="GatewayChargeQuote"/> rate snapshot: the charge is rounded up to the charge currency's minor unit, the
/// quoted charge is worth exactly the quoted invoice amount, a short payment never settles, and a surplus is converted down.
/// </summary>
public sealed class GatewayChargeQuoteTests
{
    /// <summary>The fixed moment these tests treat as the present.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A USD invoice of 2.99 charged in AMD at 390.5 AMD per USD.</summary>
    /// <returns>The quote.</returns>
    private static GatewayChargeQuote UsdToAmd() =>
        GatewayChargeQuote.Lock(7, "hosted_gateway", "ORD-1", "usd", 2.99m, "amd", "051", 390.5m, Now);

    /// <summary>The charge is converted and rounded up, never down, to the charge currency's minor unit.</summary>
    /// <param name="amount">The amount in the source currency.</param>
    /// <param name="from">The source currency code.</param>
    /// <param name="to">The charge currency code.</param>
    /// <param name="rate">The conversion rate from the source to the charge currency.</param>
    /// <param name="expected">The expected charge in minor units.</param>
    [Theory]
    [InlineData(2.99, "USD", "AMD", 390.5, 116760)] // 1167.595 AMD -> 1167.60 (AMD has two ISO decimals)
    [InlineData(1000, "AMD", "USD", 0.002561, 257)] // 2.561 USD -> 2.57
    [InlineData(1000, "AMD", "JPY", 0.39, 390)] // exact, zero-decimal currency
    [InlineData(10, "USD", "KWD", 0.30715, 3072)] // 3.0715 KWD -> 3.072
    public void ChargeMinorFor_RoundsUpToTheChargeMinorUnit(
        double amount, string from, string to, double rate, long expected)
    {
        GatewayChargeQuote.ChargeMinorFor((decimal)amount, from, to, (decimal)rate).Should().Be(expected);
    }

    /// <summary>The snapshot keeps the normalised codes, the amounts, the rate and the moment.</summary>
    [Fact]
    public void Lock_KeepsWhatWasQuoted()
    {
        var quote = UsdToAmd();

        quote.InvoiceId.Should().Be(7);
        quote.InvoiceCurrency.Should().Be("USD");
        quote.InvoiceAmountMinor.Should().Be(299);
        quote.ChargeCurrency.Should().Be("AMD");
        quote.ChargeCurrencyNumeric.Should().Be("051");
        quote.ChargeAmountMinor.Should().Be(116760);
        quote.Rate.Should().Be(390.5m);
        quote.QuotedAt.Should().Be(Now);
    }

    /// <summary>A quote converts between two currencies; the same one twice is a caller's mistake.</summary>
    [Fact]
    public void Lock_RefusesTheSameCurrency()
    {
        var act = () => GatewayChargeQuote.Lock(1, "m", "o", "USD", 1m, "usd", "840", 1m, Now);

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>A rate or amount that is not positive cannot be quoted.</summary>
    /// <param name="amount">The amount to quote.</param>
    /// <param name="rate">The conversion rate to quote.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    public void Lock_RefusesANonPositiveAmountOrRate(double amount, double rate)
    {
        var act = () => GatewayChargeQuote.Lock(1, "m", "o", "USD", (decimal)amount, "AMD", "051", (decimal)rate, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>The quoted charge is worth exactly the quoted invoice amount, whatever the rounding added.</summary>
    [Fact]
    public void ToInvoiceMinor_QuotedChargeIsTheQuotedInvoiceAmount()
    {
        UsdToAmd().ToInvoiceMinor(116760).Should().Be(299);
    }

    /// <summary>Money above the quote is converted at the locked rate and rounded down.</summary>
    [Fact]
    public void ToInvoiceMinor_SurplusIsConvertedDown()
    {
        // 390.50 AMD more is exactly 1.00 USD; 1.00 AMD more is 0.0025 USD, which rounds down to nothing.
        UsdToAmd().ToInvoiceMinor(116760 + 39050).Should().Be(399);
        UsdToAmd().ToInvoiceMinor(116760 + 100).Should().Be(299);
    }

    /// <summary>Anything short of the quote is worth less than the quoted invoice amount, so it can never settle it.</summary>
    /// <param name="paid">The paid charge amount in minor units.</param>
    [Theory]
    [InlineData(116759)]
    [InlineData(116700)]
    [InlineData(0)]
    public void ToInvoiceMinor_ShortPaymentNeverReachesTheQuote(long paid)
    {
        UsdToAmd().ToInvoiceMinor(paid).Should().BeLessThan(299);
    }

    /// <summary>The reported currency is compared as a number, so leading zeros do not matter.</summary>
    /// <param name="reported">The currency code reported by the gateway.</param>
    /// <param name="expected">Whether the reported code is the charge currency.</param>
    [Theory]
    [InlineData("051", true)]
    [InlineData("51", true)]
    [InlineData("840", false)]
    [InlineData("AMD", false)]
    public void IsChargeCurrency_ComparesTheNumericCode(string reported, bool expected)
    {
        UsdToAmd().IsChargeCurrency(reported).Should().Be(expected);
    }

    /// <summary>
    /// The rate is rounded to the stored scale (12 places) before the charge is computed, so the charge kept on the row is the
    /// one the stored rate gives: 1.0000000000004 would round 100.00 USD up to 101 JPY, the stored 1.000000000000 gives 100.
    /// </summary>
    [Fact]
    public void Lock_RoundsTheRateToTheStoredScaleBeforeComputingTheCharge()
    {
        var quote = GatewayChargeQuote.Lock(1, "m", "o", "USD", 100m, "JPY", "392", 1.0000000000004m, Now);

        quote.Rate.Should().Be(1m);
        decimal.Round(quote.Rate, GatewayChargeQuote.RateScale).Should().Be(quote.Rate);
        quote.ChargeAmountMinor.Should().Be(100);
        quote.ChargeAmountMinor.Should().Be(GatewayChargeQuote.ChargeMinorFor(100m, "USD", "JPY", quote.Rate));
    }

    /// <summary>A rate that rounds to zero at the stored scale cannot be locked.</summary>
    [Fact]
    public void Lock_RateThatRoundsToZero_IsRefused()
    {
        var act = () => GatewayChargeQuote.Lock(1, "m", "o", "USD", 100m, "JPY", "392", 0.0000000000001m, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>A refund's share of the charge is proportional to the quote, rounded down, and capped at the whole charge.</summary>
    /// <param name="invoiceMinor">The invoice amount in minor units.</param>
    /// <param name="expected">The expected charge share in minor units.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 39050)] // 100 * 116760 / 299 = 39050.17
    [InlineData(200, 78100)] // 78100.33
    [InlineData(299, 116760)] // the whole invoice amount is the whole charge
    [InlineData(500, 116760)] // never more than was charged
    public void ToChargeMinor_IsProportionalAndCapped(long invoiceMinor, long expected)
    {
        UsdToAmd().ToChargeMinor(invoiceMinor).Should().Be(expected);
    }

    /// <summary>A negative amount is a caller's mistake.</summary>
    [Fact]
    public void ToChargeMinor_Negative_Throws()
    {
        var act = () => UsdToAmd().ToChargeMinor(-1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
