namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListProductLocationNames;

/// <summary>
/// Names every location a virtual server product allows, whatever its status and however many it allows (staff view): what the
/// service and order screens show a stored location id as, and what staff pick from when importing an existing server.
/// </summary>
/// <param name="ProductId">The product. Overlaid from the route.</param>
public sealed record ListProductLocationNamesQuery(int ProductId);
