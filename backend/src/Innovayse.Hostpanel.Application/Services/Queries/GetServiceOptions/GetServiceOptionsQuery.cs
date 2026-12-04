namespace Innovayse.Hostpanel.Application.Services.Queries.GetServiceOptions;

/// <summary>Returns the configurable options one client service runs with (admin view).</summary>
/// <param name="ServiceId">The service primary key.</param>
public sealed record GetServiceOptionsQuery(int ServiceId);
