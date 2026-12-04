namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerLocations;

/// <summary>Lists the locations a virtual server platform offers, so an admin can choose one when setting up a product.</summary>
/// <param name="ServerId">The platform server whose locations are listed. Overlaid from the route.</param>
public sealed record ListVirtualServerLocationsQuery(int ServerId);
