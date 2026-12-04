using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>An issued licence a read or a rebind is for: its service, the vendor's product, the vendor's reference and its reseller account.</summary>
/// <param name="ServiceId">Internal service identifier.</param>
/// <param name="ClientId">The client who owns the service.</param>
/// <param name="VendorProductId">The vendor's product the service's product sells.</param>
/// <param name="ProvisioningRef">The vendor's reference for the licence.</param>
/// <param name="Server">The reseller account the licence was issued from.</param>
public sealed record LicenceTarget(int ServiceId, int ClientId, string VendorProductId, string ProvisioningRef, ServerConnectionDto Server);
