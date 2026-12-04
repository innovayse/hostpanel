namespace Innovayse.Hostpanel.Application.Orders.Common;

/// <summary>A client's answer to one configurable option group of an ordered product.</summary>
/// <param name="GroupId">The option group answered (see <c>GET /api/public/products/{id}/options</c>).</param>
/// <param name="OptionId">
/// The chosen option: required for a dropdown or radio group, the group's option to switch a checkbox on (none for off),
/// optional for a quantity or text group.
/// </param>
/// <param name="Quantity">The amount entered; for a quantity group only.</param>
/// <param name="Text">The value typed; for a text group only.</param>
public sealed record PlaceOrderOptionDto(int GroupId, int? OptionId = null, int? Quantity = null, string? Text = null);
