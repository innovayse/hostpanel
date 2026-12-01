namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>A signed-in client with one service on a server of a fake virtual server module.</summary>
/// <param name="Http">The client of the derived host, carrying the owner's bearer token.</param>
/// <param name="ClientId">The owner's client id.</param>
/// <param name="ServerId">The server the service is on.</param>
/// <param name="ServiceId">The service.</param>
public sealed record VirtualServerScenario(HttpClient Http, int ClientId, int ServerId, int ServiceId)
{
    /// <summary>Gets the route of the service's virtual server, to which an action's segment is added.</summary>
    public string Route => $"/api/me/services/{ServiceId}/server";
}
