namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionLicence;

/// <summary>Issues the licence of a pending licence service from the reseller account its product's server group names.</summary>
/// <param name="ServiceId">The pending service.</param>
public sealed record ProvisionLicenceCommand(int ServiceId);
