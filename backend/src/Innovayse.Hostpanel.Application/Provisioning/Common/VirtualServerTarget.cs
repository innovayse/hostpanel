using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>The virtual server behind a client service that a client action may be run on.</summary>
/// <param name="ServiceId">The client service.</param>
/// <param name="ClientId">The client the service belongs to, for the audit entry.</param>
/// <param name="ProvisioningRef">The platform's reference for the server.</param>
/// <param name="Server">The platform server the virtual server lives on.</param>
public sealed record VirtualServerTarget(int ServiceId, int ClientId, string ProvisioningRef, ServerConnectionDto Server);
