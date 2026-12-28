using Innovayse.Hostpanel.Application.Clients.Common;

namespace Innovayse.Hostpanel.Application.Orders.Common;

/// <summary>Who pays for the order an invoice was raised for.</summary>
/// <param name="OrderId">The order's primary key, or <see langword="null"/> when no order was placed for the invoice, such as an automatic renewal.</param>
/// <param name="OrderNumber">The order's number, or <see langword="null"/> when <paramref name="OrderId"/> is.</param>
/// <param name="Payer">The person who pays, or <see langword="null"/> when none is recorded.</param>
public sealed record InvoicePayerDto(int? OrderId, string? OrderNumber, ContactPersonDto? Payer);
