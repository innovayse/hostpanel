namespace Innovayse.Hostpanel.Application.Orders.Queries.GetOrderReferenceByLine;

/// <summary>Requests the order that holds an order line, for a record that only remembers the line it was created for.</summary>
/// <param name="OrderItemId">The order line.</param>
public sealed record GetOrderReferenceByLineQuery(int OrderItemId);
