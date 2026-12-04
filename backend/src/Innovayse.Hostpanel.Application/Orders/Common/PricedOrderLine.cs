using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Orders;

namespace Innovayse.Hostpanel.Application.Orders.Common;

/// <summary>
/// One checkout line after it was checked and priced, held until every line is known good so
/// nothing is created for an order that would be refused.
/// </summary>
/// <param name="Item">The line as the checkout sent it.</param>
/// <param name="ProductName">The product's name, snapshotted on the order line.</param>
/// <param name="Price">
/// The line's price in the payer's currency, after the discount of the payer's client group.
/// </param>
/// <param name="Snapshot">
/// What the product is at ordering time, carried onto the line of the order's invoice; <see langword="null"/> on a
/// domain line, which charges for a domain and not for a catalogue product.
/// </param>
/// <param name="DiscountPercent">
/// The client group discount in percent already taken off the list price on the way to <paramref name="Price"/>;
/// 0 when none was given. A bundle's discount, taken off on top of the group's, is not part of it (a fixed bundle
/// discount is an amount, not a percent), so on a bundle order <paramref name="Price"/> is lower than the list price
/// less this percent alone.
/// </param>
/// <param name="PlaceLimited">
/// Whether the line takes a place of a product with a cap on live services or a one-per-client rule, so the order holds
/// that product's lock while the places are counted and the order is saved. <see langword="false"/> on a domain line.
/// </param>
/// <param name="Options">
/// The configurable options chosen on a product line, each priced in the payer's currency and after the client group's
/// discount and, on a bundle order, the bundle's; empty for none and on a domain line. They are billed on lines of
/// their own beside <paramref name="Price"/>, which stays the product's alone.
/// </param>
/// <param name="LicenceBinding">The normalised address a licence line is bound to, or <see langword="null"/> for any other line.</param>
/// <param name="LocationId">
/// The location the line's virtual server is created in, resolved against the product; <see langword="null"/> for the
/// platform's default and on a domain line.
/// </param>
/// <param name="SshPublicKey">The canonical SSH public key the line's virtual server is created with, or <see langword="null"/> for none.</param>
public sealed record PricedOrderLine(
    PlaceOrderItemDto Item,
    string ProductName,
    decimal Price,
    ProductSnapshot? Snapshot,
    decimal DiscountPercent = 0m,
    bool PlaceLimited = false,
    IReadOnlyList<OrderOptionLine>? Options = null,
    string? LocationId = null,
    string? LicenceBinding = null,
    string? SshPublicKey = null)
{
    /// <summary>Gets the chosen options, empty when there are none.</summary>
    public IReadOnlyList<OrderOptionLine> ChosenOptions => Options ?? [];

    /// <summary>Gets what the line charges on the order's invoice: the product's price, its options' recurring and setup amounts.</summary>
    public decimal Total => Price + ChosenOptions.Sum(o => o.Charge.Recurring + o.Charge.Setup);
}
