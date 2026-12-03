using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// Reads the currency a hosted-gateway session charged in, so a refund instruction tells the plugin which currency its
/// amounts are in. A session converted at payment charged in its <see cref="Domain.Billing.GatewayChargeQuote"/>'s currency;
/// any other session charged in the invoice currency.
/// </summary>
public static class GatewayChargeCurrencyQueries
{
    /// <summary>The ISO 4217 numeric code of the currency one gateway session charged in.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="module">The plugin id of the session.</param>
    /// <param name="gatewayOrderId">The gateway-side order of the session.</param>
    /// <param name="invoiceCurrency">The ISO 4217 alpha code of the invoice the session paid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The numeric code, or <see langword="null"/> when the invoice currency is not configured, in which case the plugin
    /// reads the amounts in its own currency as it did before the host sent one.
    /// </returns>
    public static async Task<string?> ChargeCurrencyNumericAsync(
        this IHostpanelDbContext context, string module, string gatewayOrderId, string invoiceCurrency, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        // (module, order id) is unique, so this is the one quote of the session, if it was converted.
        var quoted = await context.GatewayChargeQuotes
            .AsNoTracking()
            .Where(q => q.GatewayModuleId == module && q.GatewayOrderId == gatewayOrderId)
            .Select(q => q.ChargeCurrencyNumeric)
            .FirstOrDefaultAsync(ct);
        if (quoted is not null)
        {
            return quoted;
        }

        return await context.Currencies
            .AsNoTracking()
            .Where(c => c.Code == invoiceCurrency)
            .Select(c => c.Numeric)
            .FirstOrDefaultAsync(ct);
    }
}
