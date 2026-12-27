namespace Innovayse.Hostpanel.Application.Orders.Common;

/// <summary>Names an order, so another module can show and link it without reading the order tables.</summary>
/// <param name="OrderId">Primary key of the order.</param>
/// <param name="OrderNumber">The order's number, as staff and the client know it.</param>
public sealed record OrderReferenceDto(int OrderId, string OrderNumber);
