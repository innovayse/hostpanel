namespace Innovayse.Hostpanel.API.Responses;

/// <summary>What the portal may offer for the virtual server behind a service, as it goes over the wire.</summary>
/// <param name="IsVirtualServer">Whether the service is an active virtual server; <see langword="false"/> hides the portal's server card.</param>
/// <param name="Actions">The wire names of the actions on offer: <c>start</c>, <c>stop</c>, <c>reboot</c>, <c>rebuild</c>, <c>root-password</c>, <c>console</c>, <c>usage</c>.</param>
public sealed record VirtualServerCapabilitiesResponse(bool IsVirtualServer, IReadOnlyList<string> Actions);
