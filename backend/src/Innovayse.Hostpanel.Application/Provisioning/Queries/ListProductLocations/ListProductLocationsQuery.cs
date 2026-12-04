namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListProductLocations;

/// <summary>Lists the locations a client may choose when ordering a virtual server product.</summary>
/// <param name="ProductId">The product being ordered. Overlaid from the route.</param>
public sealed record ListProductLocationsQuery(int ProductId);
