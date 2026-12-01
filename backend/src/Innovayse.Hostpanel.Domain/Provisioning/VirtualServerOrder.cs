namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>
/// Request to read from, or open a session on, one provisioned virtual server: its usage or a console address. Neither changes the server.
/// </summary>
/// <param name="ServiceId">Internal service identifier from the platform.</param>
/// <param name="ProvisioningRef">The platform's reference for the server.</param>
public record VirtualServerOrder(int ServiceId, string ProvisioningRef);
