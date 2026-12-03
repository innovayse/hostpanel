namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>
/// Request to reinstall a provisioned account from its package: the account and its reference stay, its contents are rebuilt
/// as on a fresh create. Destructive, so it is only sent on an explicit request by staff or by a client the product allows.
/// </summary>
/// <param name="ServiceId">Internal service identifier from the platform.</param>
/// <param name="ProvisioningRef">Provider-assigned reference for the account.</param>
public record ReinstallAccountOrder(int ServiceId, string ProvisioningRef);
