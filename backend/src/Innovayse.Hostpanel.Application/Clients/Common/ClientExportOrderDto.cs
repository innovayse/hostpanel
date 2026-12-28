using Innovayse.Hostpanel.Domain.Orders.Enums;

namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>One order, as the <c>orders</c> section of a client data export lists it.</summary>
/// <param name="Id">The order's primary key.</param>
/// <param name="OrderNumber">The human-facing order number.</param>
/// <param name="Status">Order status.</param>
/// <param name="CreatedAt">When the order was placed.</param>
/// <param name="InvoiceId">The invoice raised for it, or null when it has none.</param>
/// <param name="Payer">Who pays for it, or null for an order placed before payers were recorded.</param>
public sealed record ClientExportOrderDto(
    int Id,
    string OrderNumber,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    int? InvoiceId,
    ContactPersonDto? Payer);
