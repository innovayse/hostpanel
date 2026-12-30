using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Application.Orders.Extensions;

/// <summary>Extension methods the order flow uses to put a <see cref="PricedOrderLine"/> into words and lines for an invoice.</summary>
public static class PricedOrderLineExtensions
{
    /// <summary>
    /// The invoice line text for an order line: the product, for a domain registration the domain it is for, and for a line of
    /// a bundle order the bundle it was sold in. A domain renewal or transfer says so instead of naming the product, which
    /// is the same one a registration is sold as.
    /// </summary>
    /// <remarks>
    /// The text never outgrows <see cref="InvoiceItem.DescriptionMaxLength"/>, which the invoice refuses. When the
    /// product, the domain and the bundle together would, the product and domain part is cut and the bundle's name
    /// is kept whole: a bundle's name is capped at <see cref="ProductBundle.NameMaxLength"/>, so it always fits.
    /// </remarks>
    /// <param name="line">The priced line.</param>
    /// <param name="bundleName">The name of the bundle the order is placed from, or <see langword="null"/> for an ordinary order.</param>
    /// <returns>The description the invoice carries.</returns>
    public static string Describe(this PricedOrderLine line, string? bundleName)
    {
        ArgumentNullException.ThrowIfNull(line);

        var description = string.IsNullOrWhiteSpace(line.Item.Domain)
            ? line.ProductName
            : line.Item.DomainAction switch
            {
                DomainAction.Renew => $"Domain renewal: {line.Item.Domain}",
                DomainAction.Transfer => $"Domain transfer: {line.Item.Domain}",
                DomainAction.Register => $"{line.ProductName} ({line.Item.Domain})",
                _ => line.ProductName,
            };
        var suffix = bundleName is null ? string.Empty : $" ({bundleName})";

        var room = InvoiceItem.DescriptionMaxLength - suffix.Length;
        return (description.Length > room ? description[..room] : description) + suffix;
    }

    /// <summary>
    /// The invoice lines an order line raises: the product at its price, then, for each chosen option that costs
    /// something, its recurring amount and its setup fee on lines of their own, so the invoice shows the base price and
    /// every option apart.
    /// </summary>
    /// <remarks>
    /// Only the product's line carries the product snapshot: fulfilment plugins deliver what a snapshotted line sold,
    /// and an option line carrying it too would have the product delivered once per option.
    /// </remarks>
    /// <param name="line">The priced line.</param>
    /// <param name="bundleName">The name of the bundle the order is placed from, or <see langword="null"/> for an ordinary order.</param>
    /// <returns>The invoice lines, the product's first.</returns>
    public static IEnumerable<OrderInvoiceItemDto> ToInvoiceItems(this PricedOrderLine line, string? bundleName)
    {
        ArgumentNullException.ThrowIfNull(line);

        yield return new OrderInvoiceItemDto(line.Describe(bundleName), line.Price, 1, line.Snapshot, line.DiscountPercent);

        foreach (var option in line.ChosenOptions)
        {
            if (option.Charge.Recurring > 0m)
            {
                yield return new OrderInvoiceItemDto(
                    DescribeOption(line.ProductName, option.Choice, null), option.Charge.Recurring, 1, null, line.DiscountPercent);
            }

            if (option.Charge.Setup > 0m)
            {
                yield return new OrderInvoiceItemDto(
                    DescribeOption(line.ProductName, option.Choice, "setup fee"), option.Charge.Setup, 1, null, line.DiscountPercent);
            }
        }
    }

    /// <summary>The invoice text of an option: the product, the group's question and the answer, cut to what a line holds.</summary>
    /// <param name="productName">The product the option was chosen for.</param>
    /// <param name="choice">The chosen option.</param>
    /// <param name="note">A note in brackets after the answer, or <see langword="null"/>.</param>
    /// <returns>The description, at most <see cref="InvoiceItem.DescriptionMaxLength"/> characters.</returns>
    private static string DescribeOption(string productName, ChosenProductOption choice, string? note)
    {
        var quantity = choice.Type == ProductOptionType.Quantity ? $" x {choice.Quantity}" : string.Empty;
        var suffix = note is null ? string.Empty : $" ({note})";
        var text = $"{productName} - {choice.GroupName}: {choice.Value}{quantity}{suffix}";
        return text.Length > InvoiceItem.DescriptionMaxLength ? text[..InvoiceItem.DescriptionMaxLength] : text;
    }
}
