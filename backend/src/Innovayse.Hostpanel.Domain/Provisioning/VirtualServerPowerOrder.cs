using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>
/// Request to power a provisioned virtual server on or off, or to restart it.
/// </summary>
/// <param name="ServiceId">Internal service identifier from the platform.</param>
/// <param name="ProvisioningRef">The platform's reference for the server.</param>
/// <param name="Action">What to do with the server's power.</param>
public record VirtualServerPowerOrder(int ServiceId, string ProvisioningRef, VirtualServerPowerAction Action);
