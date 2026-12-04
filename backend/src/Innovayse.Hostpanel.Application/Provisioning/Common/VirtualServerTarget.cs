using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>The virtual server behind a client service that a client action may be run on.</summary>
/// <param name="ServiceId">The client service.</param>
/// <param name="ClientId">The client the service belongs to, for the audit entry.</param>
/// <param name="ProductId">The product the service was ordered from, whose rebuild images restrict what a client may install.</param>
/// <param name="ProvisioningRef">The platform's reference for the server.</param>
/// <param name="Server">The platform server the virtual server lives on.</param>
/// <param name="SshKeyOnly">Whether the server has no root password and is reached only with its SSH key: no password is shown or reset for it.</param>
/// <param name="SshPublicKey">The SSH public key the service's server was created with, or <see langword="null"/> for none; a rebuild authorizes it again.</param>
/// <param name="SshKeyRequired">Whether the platform's plugin creates and rebuilds servers only with an SSH public key.</param>
public sealed record VirtualServerTarget(
    int ServiceId,
    int ClientId,
    int ProductId,
    string ProvisioningRef,
    ServerConnectionDto Server,
    bool SshKeyOnly = false,
    string? SshPublicKey = null,
    bool SshKeyRequired = false);
