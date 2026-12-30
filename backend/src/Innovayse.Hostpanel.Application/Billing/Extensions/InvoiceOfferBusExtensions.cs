using Innovayse.Hostpanel.Application.Products.Queries.FindOfferOwners;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>The one question about the plugin offers an invoice charges for.</summary>
public static class InvoiceOfferBusExtensions
{
    /// <summary>Asks the Products module which plugins own an offer that a line of the invoice charges for.</summary>
    /// <param name="bus">The message bus the products are asked about over.</param>
    /// <param name="invoice">The invoice, with its items loaded.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Each owner once; empty when the invoice charges for no offer.</returns>
    /// <exception cref="InvalidOperationException">
    /// The owners could not be read. An answer that could not be obtained must not pass for "no offer".
    /// </exception>
    public static async Task<IReadOnlyList<string>> OfferOwnersOfAsync(this IMessageBus bus, Invoice invoice, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(invoice);

        var productIds = invoice.Items
            .Where(i => i.ProductSnapshot is not null)
            .Select(i => i.ProductSnapshot!.ProductId)
            .Distinct()
            .ToList();
        if (productIds.Count == 0)
        {
            return [];
        }

        var owners = await bus.InvokeAsync<Result<IReadOnlyList<string>>>(new FindOfferOwnersQuery(productIds), ct);
        return owners.Value
            ?? throw new InvalidOperationException($"The offers of invoice {invoice.Id} could not be read.");
    }
}
