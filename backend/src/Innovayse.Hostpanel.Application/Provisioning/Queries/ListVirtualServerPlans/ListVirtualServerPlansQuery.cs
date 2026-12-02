namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerPlans;

/// <summary>Lists the plans a virtual server platform offers, so an admin can choose them when setting up a product instead of typing a name.</summary>
/// <param name="ServerId">The platform server whose plans are listed. Overlaid from the route.</param>
public sealed record ListVirtualServerPlansQuery(int ServerId);
