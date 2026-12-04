namespace Innovayse.Hostpanel.Application.Services.Queries.GetServiceBrief;

/// <summary>Reads the owner, status and billing cycle of one service, for a module that does not own the services tables.</summary>
/// <param name="ServiceId">The service.</param>
public sealed record GetServiceBriefQuery(int ServiceId);
