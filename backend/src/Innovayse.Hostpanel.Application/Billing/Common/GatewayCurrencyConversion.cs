using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Application.Admin.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// The one rule for paying through a gateway that cannot charge the payer's currency: when the operator allows the module to
/// convert (<see cref="BillingSettingKeys.GatewayCurrencyConversionModules"/>) and the gateway accepts another currency the
/// panel offers, the payment is charged in that currency at the panel's exchange rate. Provider-agnostic: it asks the plugin
/// only <see cref="IPaymentPlugin.AcceptsCurrency"/> and never names a gateway. Both the method list and the payment start ask
/// this one class, so a method offered with a conversion is the one the start then charges.
/// </summary>
public sealed class GatewayCurrencyConversion
{
    /// <summary>The module's data context, for the panel's currencies and their rates.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the operator's list of modules allowed to convert and the oldest rate a conversion accepts.</summary>
    private readonly SettingSource _settings;

    /// <summary>The clock a rate's age is measured against.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes the service.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="settings">Reads the operator's settings.</param>
    /// <param name="clock">The clock a rate's age is measured against.</param>
    public GatewayCurrencyConversion(IHostpanelDbContext context, SettingSource settings, IClock clock)
    {
        _context = context;
        _settings = settings;
        _clock = clock;
    }

    /// <summary>
    /// Picks the currency a gateway that does not accept <paramref name="payerCurrency"/> charges instead, with the rate of
    /// this moment. Among the enabled currencies the gateway accepts and whose rate is fresh, its own declared currency is
    /// preferred, then the panel's base currency, then the first by code, so the choice is stable.
    /// </summary>
    /// <remarks>
    /// A conversion at a stale rate would charge the payer a figure the panel can no longer stand behind, so a rate older
    /// than <see cref="BillingSettingKeys.GatewayCurrencyConversionMaxRateAgeHours"/> refuses it: the payer's currency with
    /// a stale rate refuses every conversion, a charge currency with a stale rate is not a candidate. The base currency
    /// (its rate is fixed at one) and a rate the operator pinned by hand (the refresh skips it on purpose) are never stale.
    /// </remarks>
    /// <param name="plugin">The payment plugin.</param>
    /// <param name="module">The plugin id, matched against the operator's list.</param>
    /// <param name="payerCurrency">The currency the payer owes in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The charge currency and rate, or <see langword="null"/> when the module may not convert, a rate is too old, or the module accepts no enabled currency.</returns>
    public async Task<GatewayChargeConversion?> ChooseAsync(
        IPaymentPlugin plugin, string module, Currency payerCurrency, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        ArgumentNullException.ThrowIfNull(payerCurrency);

        if (payerCurrency.RateToBase <= 0)
        {
            return null;
        }

        var policy = await ReadPolicyAsync(ct);
        if (!policy.Modules.Contains(module) || !IsFresh(payerCurrency, policy.MaxRateAge))
        {
            return null;
        }

        var candidates = await _context.Currencies
            .AsNoTracking()
            .Where(c => c.IsEnabled && c.Code != payerCurrency.Code && c.RateToBase > 0)
            .OrderBy(c => c.Code)
            .ToListAsync(ct);

        var charge = candidates
            .Where(c => IsFresh(c, policy.MaxRateAge) && plugin.AcceptsCurrency(c.Numeric))
            .OrderByDescending(c => string.Equals(c.Numeric, plugin.CurrencyCode, StringComparison.Ordinal))
            .ThenByDescending(c => c.IsBase)
            .FirstOrDefault();

        return charge is null
            ? null
            : new GatewayChargeConversion(charge.Code, charge.Numeric, charge.Decimals, RateBetween(payerCurrency, charge));
    }

    /// <summary>Whether the operator allows the module to charge in a converted currency.</summary>
    /// <param name="module">The plugin id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the module is on the operator's list.</returns>
    public async Task<bool> IsAllowedAsync(string module, CancellationToken ct) =>
        (await ReadPolicyAsync(ct)).Modules.Contains(module);

    /// <summary>Reads the operator's conversion settings in one round trip.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The allowed modules and the oldest rate a conversion accepts.</returns>
    private async Task<ConversionPolicy> ReadPolicyAsync(CancellationToken ct)
    {
        var modulesKey = BillingSettingKeys.GatewayCurrencyConversionModules;
        var ageKey = BillingSettingKeys.GatewayCurrencyConversionMaxRateAgeHours;
        var rows = await _settings.ReadRowsAsync([modulesKey, ageKey], ct);

        var modules = _settings.Value(rows, modulesKey)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.Ordinal);

        // The pattern admits only 1..720, so a value that passed it parses; the fallback guards a catalogue change.
        var hours = int.TryParse(_settings.Value(rows, ageKey), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : BillingSettingKeys.DefaultGatewayCurrencyConversionMaxRateAgeHours;

        return new ConversionPolicy(modules, TimeSpan.FromHours(hours));
    }

    /// <summary>Whether a currency's rate is recent enough to convert at.</summary>
    /// <param name="currency">The currency.</param>
    /// <param name="maxAge">The oldest rate accepted.</param>
    /// <returns><see langword="true"/> for the base currency, a pinned rate, or a rate updated within <paramref name="maxAge"/>.</returns>
    private bool IsFresh(Currency currency, TimeSpan maxAge) =>
        currency.IsBase
        || currency.IsRateManual
        || (currency.RateUpdatedAt is { } updated && _clock.UtcNow - updated <= maxAge);

    /// <summary>
    /// The rate between two panel currencies: how many units of <paramref name="to"/> one unit of <paramref name="from"/>
    /// is worth, through the base currency both rates are stored against (<see cref="Currency.ConvertAmount"/>).
    /// </summary>
    /// <param name="from">The payer's currency.</param>
    /// <param name="to">The charge currency.</param>
    /// <returns>The rate, unrounded.</returns>
    private static decimal RateBetween(Currency from, Currency to) => Currency.ConvertAmount(1m, from.RateToBase, to.RateToBase);

    /// <summary>The operator's conversion settings.</summary>
    /// <param name="Modules">The plugin ids allowed to convert.</param>
    /// <param name="MaxRateAge">The oldest rate a conversion accepts.</param>
    private sealed record ConversionPolicy(IReadOnlySet<string> Modules, TimeSpan MaxRateAge);
}

/// <summary>The currency a gateway charges instead of the payer's, and the rate it is converted at.</summary>
/// <param name="Code">ISO 4217 alpha code of the charge currency.</param>
/// <param name="Numeric">ISO 4217 numeric code of the charge currency, as plugins are told it.</param>
/// <param name="Decimals">How many decimals the panel shows for the charge currency.</param>
/// <param name="Rate">Charge-currency units per payer-currency unit.</param>
public sealed record GatewayChargeConversion(string Code, string Numeric, int Decimals, decimal Rate);
