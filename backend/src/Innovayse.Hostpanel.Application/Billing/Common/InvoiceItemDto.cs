namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>DTO representing a single line item on an invoice.</summary>
/// <param name="Id">Line item primary key.</param>
/// <param name="Description">Human-readable charge description.</param>
/// <param name="UnitPrice">Price per unit.</param>
/// <param name="Quantity">Number of units.</param>
/// <param name="Amount">Line total (UnitPrice × Quantity).</param>
/// <param name="DiscountPercent">
/// The client group discount in percent already taken off the list price on the way to <c>UnitPrice</c>, as it was when
/// the line was billed; 0 for a line without one. A product bundle's discount is not part of it, so on a bundle order's
/// line <c>UnitPrice</c> is lower than the list price less this percent alone.
/// </param>
/// <param name="TaxRate">The tax rate in percent the line was taxed at; 0 when the invoice carries no tax.</param>
/// <param name="TaxAmount">The tax on the line, in the invoice currency; the lines' tax adds up to the invoice's tax.</param>
/// <param name="Sku">The SKU of the product the line was sold from, read from the line's product snapshot; null for a line without one (a domain, a manual line).</param>
public sealed record InvoiceItemDto(
    int Id,
    string Description,
    decimal UnitPrice,
    int Quantity,
    decimal Amount,
    decimal DiscountPercent,
    decimal TaxRate,
    decimal TaxAmount,
    string? Sku);
