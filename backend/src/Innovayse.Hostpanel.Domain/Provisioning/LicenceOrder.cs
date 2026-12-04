namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>Request to read one issued licence.</summary>
/// <param name="ServiceId">Internal service identifier.</param>
/// <param name="ProvisioningRef">The vendor's reference for the licence.</param>
public sealed record LicenceOrder(int ServiceId, string ProvisioningRef);
