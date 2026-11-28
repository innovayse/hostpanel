using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Queries.ListPaymentMethodNames;

/// <summary>
/// Names every gateway id the billing records store, and every installed payment plugin, through
/// <see cref="PaymentGatewayNames"/>, so both frontends show one name for one id. The orders, services and domains
/// store the same ids their invoices are raised with, so Billing's own invoices and ledger cover them.
/// </summary>
public sealed class ListPaymentMethodNamesHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The loaded plugins, whose payment manifests add the installed gateways.</summary>
    private readonly IPluginRegistry _plugins;

    /// <summary>The one namer of gateway ids.</summary>
    private readonly PaymentGatewayNames _names;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="plugins">The loaded plugins, whose payment manifests add the installed gateways.</param>
    /// <param name="names">The one namer of gateway ids.</param>
    public ListPaymentMethodNamesHandler(IHostpanelDbContext context, IPluginRegistry plugins, PaymentGatewayNames names)
    {
        _context = context;
        _plugins = plugins;
        _names = names;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query, which carries no input.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The name of each gateway id; built-in methods are left out, as each frontend translates them.</returns>
    public async Task<Result<IReadOnlyList<PaymentMethodNameDto>>> HandleAsync(ListPaymentMethodNamesQuery query, CancellationToken ct)
    {
        var invoiceMethods = await _context.Invoices.AsNoTracking()
            .Where(i => i.PaymentMethod != null)
            .Select(i => i.PaymentMethod ?? string.Empty)
            .Distinct()
            .ToListAsync(ct);
        var ledgerMethods = await _context.Transactions.AsNoTracking()
            .Select(t => t.PaymentMethod)
            .Distinct()
            .ToListAsync(ct);
        var paymentGateways = await _context.InvoiceTransactions.AsNoTracking()
            .Select(t => t.Gateway)
            .Distinct()
            .ToListAsync(ct);
        var installed = _plugins.GetLoadedManifests().Where(m => m.Type == PluginType.Payment).Select(m => m.Id);

        var names = await _names.NameAsync([.. invoiceMethods, .. ledgerMethods, .. paymentGateways, .. installed], ct);
        return Result<IReadOnlyList<PaymentMethodNameDto>>.Success(
            names.Select(n => new PaymentMethodNameDto(n.Key, n.Value)).OrderBy(n => n.Method, StringComparer.OrdinalIgnoreCase).ToList());
    }
}
