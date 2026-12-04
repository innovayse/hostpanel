namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>Request to move one issued licence to another IP address or host name.</summary>
/// <param name="ServiceId">Internal service identifier.</param>
/// <param name="ProvisioningRef">The vendor's reference for the licence.</param>
/// <param name="ProductId">The vendor's product the licence is for.</param>
/// <param name="Binding">The normalised IP address or host name to move the licence to.</param>
/// <param name="Reference">The host's stable reference for the service, as it was sent to the issue.</param>
public sealed record LicenceRebindOrder(int ServiceId, string ProvisioningRef, string ProductId, string Binding, string Reference);
