using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Domain.Settings.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Settings;

/// <summary>The billing setting vocabulary.</summary>
public sealed class BillingSettingKeysTests
{
    /// <summary>Every default passes its own pattern.</summary>
    [Fact]
    public void Defaults_MatchTheirPatterns()
    {
        foreach (var (key, value, _) in BillingSettingKeys.Defaults)
        {
            BillingSettingKeys.Patterns[key].Regex.IsMatch(value).Should().BeTrue(key);
        }
    }

    /// <summary>Downgrades wait for staff until the operator switches the automatic approval on.</summary>
    [Fact]
    public void AutoApproveDowngrades_IsOffByDefault_AndTakesTrueOrFalseOnly()
    {
        var seeded = BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.AutoApproveDowngrades);
        var pattern = BillingSettingKeys.Patterns[BillingSettingKeys.AutoApproveDowngrades];

        seeded.Value.Should().Be("false");
        pattern.Regex.IsMatch("TRUE").Should().BeTrue();
        pattern.Regex.IsMatch("yes").Should().BeFalse();
    }

    /// <summary>Automatic tax is on until the operator switches it off, and the switch takes true or false only.</summary>
    [Fact]
    public void TaxEnabled_IsOnByDefault_AndTakesTrueOrFalseOnly()
    {
        var seeded = BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.TaxEnabled);
        var pattern = BillingSettingKeys.Patterns[BillingSettingKeys.TaxEnabled];

        seeded.Value.Should().Be("true");
        pattern.Regex.IsMatch("FALSE").Should().BeTrue();
        pattern.Regex.IsMatch("off").Should().BeFalse();
    }

    /// <summary>The rate source is the national bank until the operator picks another, and every provider name in any case is accepted and stored as the member name.</summary>
    [Fact]
    public void RateProvider_IsTheNationalBankByDefault_AndTakesAProviderNameInAnyCase()
    {
        var seeded = BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.RateProvider);
        var pattern = BillingSettingKeys.Patterns[BillingSettingKeys.RateProvider];

        seeded.Value.Should().Be(nameof(ExchangeRateProvider.Cba));
        foreach (var name in Enum.GetNames<ExchangeRateProvider>())
        {
            pattern.Regex.IsMatch(name.ToUpperInvariant()).Should().BeTrue(name);
            pattern.Canonical(name.ToLowerInvariant()).Should().Be(name);
        }

        pattern.Regex.IsMatch("Boe").Should().BeFalse();
        pattern.Regex.IsMatch(string.Empty).Should().BeFalse();
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.RateProvider).Should().BeFalse();
    }

    /// <summary>The seller's country starts empty (destination rates off), may be cleared again, and takes a two-letter code in either case.</summary>
    /// <param name="value">The setting value.</param>
    /// <param name="ok">Whether the value is accepted.</param>
    [Theory]
    [InlineData("", true)]
    [InlineData("DE", true)]
    [InlineData("de", true)]
    [InlineData("D", false)]
    [InlineData("DEU", false)]
    [InlineData("1A", false)]
    public void SellerCountry_IsEmptyByDefault_AndTakesATwoLetterCode(string value, bool ok)
    {
        var seeded = BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.SellerCountry);
        var pattern = BillingSettingKeys.Patterns[BillingSettingKeys.SellerCountry];

        seeded.Value.Should().BeEmpty();
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.SellerCountry).Should().BeTrue();
        pattern.Regex.IsMatch(value).Should().Be(ok);
        pattern.Canonical("de").Should().Be("DE");
    }

    /// <summary>The day lists accept what an operator types and refuse the rest.</summary>
    /// <param name="value">The setting value.</param>
    /// <param name="ok">Whether the value is accepted.</param>
    [Theory]
    [InlineData("7,3,1", true)]
    [InlineData("14", true)]
    [InlineData("7, 3", true)]
    [InlineData("0", false)]
    [InlineData("91", false)]
    [InlineData("a,b", false)]
    public void ReminderDays_Pattern(string value, bool ok)
    {
        BillingSettingKeys.Patterns[BillingSettingKeys.ReminderDays].Regex.IsMatch(value).Should().Be(ok);
    }

    /// <summary>The lead time starts at one day; the overdue grace may be zero. Both stop at 90.</summary>
    /// <param name="value">The candidate value.</param>
    /// <param name="leadOk">Whether invoice_days_before accepts it.</param>
    /// <param name="graceOk">Whether suspend_after_overdue_days accepts it.</param>
    [Theory]
    [InlineData("0", false, true)]
    [InlineData("1", true, true)]
    [InlineData("14", true, true)]
    [InlineData("90", true, true)]
    [InlineData("91", false, false)]
    [InlineData("01", false, false)]
    public void DayCount_Patterns(string value, bool leadOk, bool graceOk)
    {
        BillingSettingKeys.Patterns[BillingSettingKeys.InvoiceDaysBefore].Regex.IsMatch(value).Should().Be(leadOk);
        BillingSettingKeys.Patterns[BillingSettingKeys.SuspendAfterOverdueDays].Regex.IsMatch(value).Should().Be(graceOk);
    }

    /// <summary>The delay before automatic termination is at least one day and at most 90, and its default is valid.</summary>
    /// <param name="value">The candidate value.</param>
    /// <param name="ok">Whether terminate_after_suspended_days accepts it.</param>
    [Theory]
    [InlineData("0", false)]
    [InlineData("1", true)]
    [InlineData("14", true)]
    [InlineData("90", true)]
    [InlineData("91", false)]
    [InlineData("", false)]
    public void TerminateAfterSuspendedDays_Pattern(string value, bool ok)
    {
        BillingSettingKeys.Patterns[BillingSettingKeys.TerminateAfterSuspendedDays].Regex.IsMatch(value).Should().Be(ok);
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.TerminateAfterSuspendedDays).Should().BeFalse();
    }

    /// <summary>Each day-count key says its own range in the refusal text.</summary>
    [Fact]
    public void DayCount_ExpectedText()
    {
        BillingSettingKeys.Patterns[BillingSettingKeys.InvoiceDaysBefore].Expected.Should().Be("a whole number of days from 1 to 90");
        BillingSettingKeys.Patterns[BillingSettingKeys.SuspendAfterOverdueDays].Expected.Should().Be("a whole number of days from 0 to 90");
    }

    /// <summary><see cref="BillingSettingKeys.MaxDays"/> is exactly the largest day count the patterns accept.</summary>
    [Fact]
    public void MaxDays_IsThePatternsUpperBound()
    {
        var max = BillingSettingKeys.MaxDays.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var over = (BillingSettingKeys.MaxDays + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var key in new[] { BillingSettingKeys.InvoiceDaysBefore, BillingSettingKeys.ReminderDays })
        {
            BillingSettingKeys.Patterns[key].Regex.IsMatch(max).Should().BeTrue(key);
            BillingSettingKeys.Patterns[key].Regex.IsMatch(over).Should().BeFalse(key);
        }
    }

    /// <summary>Reminders can be switched off by clearing the list; the other keys cannot be emptied.</summary>
    [Fact]
    public void OnlyReminderDays_AllowsEmpty()
    {
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.ReminderDays).Should().BeTrue();
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.InvoiceDaysBefore).Should().BeFalse();
    }

    /// <summary>The top-up limits are money above zero with at most two decimals, and refuse anything else.</summary>
    /// <param name="value">The candidate value.</param>
    /// <param name="ok">Whether both limit keys accept it.</param>
    [Theory]
    [InlineData("5", true)]
    [InlineData("1000", true)]
    [InlineData("0.01", true)]
    [InlineData("12.5", true)]
    [InlineData("12.50", true)]
    [InlineData("0", false)]
    [InlineData("0.00", false)]
    [InlineData("-5", false)]
    [InlineData("1.234", false)]
    [InlineData("", false)]
    [InlineData("ten", false)]
    [InlineData("1,000", false)]
    [InlineData("1234567890", false)]
    public void TopUpLimits_Pattern(string value, bool ok)
    {
        BillingSettingKeys.Patterns[BillingSettingKeys.CreditTopUpMinimum].Regex.IsMatch(value).Should().Be(ok);
        BillingSettingKeys.Patterns[BillingSettingKeys.CreditTopUpMaximum].Regex.IsMatch(value).Should().Be(ok);
    }

    /// <summary>The seeded limits are a usable range: a minimum below the maximum, and neither can be cleared.</summary>
    [Fact]
    public void TopUpLimits_SeedAUsableRangeAndCannotBeEmptied()
    {
        var minimum = decimal.Parse(
            BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.CreditTopUpMinimum).Value,
            System.Globalization.CultureInfo.InvariantCulture);
        var maximum = decimal.Parse(
            BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.CreditTopUpMaximum).Value,
            System.Globalization.CultureInfo.InvariantCulture);

        minimum.Should().BePositive().And.BeLessThan(maximum);
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.CreditTopUpMinimum).Should().BeFalse();
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.CreditTopUpMaximum).Should().BeFalse();
    }

    /// <summary>No gateway converts currencies until the operator lists it; the list is cleaned to distinct trimmed ids.</summary>
    /// <param name="value">The setting value to validate.</param>
    /// <param name="ok">Whether the value is expected to be accepted.</param>
    [Theory]
    [InlineData("", true)]
    [InlineData("hosted_gateway", true)]
    [InlineData(" hosted_gateway , other-pay ", true)]
    [InlineData("a.b_c-1", true)]
    [InlineData(",", false)]
    [InlineData("bad id", false)]
    [InlineData("-leading", false)]
    public void GatewayCurrencyConversionModules_IsEmptyByDefault_AndTakesModuleIds(string value, bool ok)
    {
        var seeded = BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.GatewayCurrencyConversionModules);
        var pattern = BillingSettingKeys.Patterns[BillingSettingKeys.GatewayCurrencyConversionModules];

        seeded.Value.Should().BeEmpty();
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.GatewayCurrencyConversionModules).Should().BeTrue();
        pattern.Regex.IsMatch(value).Should().Be(ok);
        pattern.Canonical(" a , b ,a ").Should().Be("a,b");
    }

    /// <summary>The oldest rate a conversion accepts seeds at the default and takes whole hours from 1 to 720 only.</summary>
    /// <param name="value">The setting value to validate.</param>
    /// <param name="ok">Whether the value is expected to be accepted.</param>
    [Theory]
    [InlineData("1", true)]
    [InlineData("48", true)]
    [InlineData("99", true)]
    [InlineData("100", true)]
    [InlineData("719", true)]
    [InlineData("720", true)]
    [InlineData("0", false)]
    [InlineData("721", false)]
    [InlineData("800", false)]
    [InlineData("048", false)]
    [InlineData("1.5", false)]
    [InlineData("", false)]
    public void GatewayCurrencyConversionMaxRateAgeHours_SeedsTheDefault_AndTakesHoursUpTo720(string value, bool ok)
    {
        var seeded = BillingSettingKeys.Defaults.Single(d => d.Key == BillingSettingKeys.GatewayCurrencyConversionMaxRateAgeHours);
        var pattern = BillingSettingKeys.Patterns[BillingSettingKeys.GatewayCurrencyConversionMaxRateAgeHours];

        seeded.Value.Should().Be(BillingSettingKeys.DefaultGatewayCurrencyConversionMaxRateAgeHours.ToString(System.Globalization.CultureInfo.InvariantCulture));
        BillingSettingKeys.AllowsEmpty(BillingSettingKeys.GatewayCurrencyConversionMaxRateAgeHours).Should().BeFalse();
        pattern.Regex.IsMatch(value).Should().Be(ok);
    }

    /// <summary>No billing key leaks into the anonymous storefront settings.</summary>
    [Fact]
    public void NoBillingKeyIsPublic()
    {
        BillingSettingKeys.Defaults.Select(d => d.Key).Should().NotIntersectWith(PortalSettingKeys.Public);
    }
}
