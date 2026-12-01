namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerReconciliation;

/// <summary>Compares the servers a virtual server platform holds with the services of the host that stand on it. Read only.</summary>
/// <param name="ServerId">The platform server whose servers are listed. Overlaid from the route.</param>
public sealed record ListVirtualServerReconciliationQuery(int ServerId);
