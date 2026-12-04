using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>What a client may do with the virtual server behind one of their services.</summary>
/// <param name="IsVirtualServer">Whether the service is an active virtual server; <see langword="false"/> hides the portal's server card.</param>
/// <param name="Actions">The actions the plugin supports and the service's state allows; empty when <paramref name="IsVirtualServer"/> is <see langword="false"/>.</param>
/// <param name="SshKeyOnly">Whether the server has no root password and is reached only with its SSH key, so the portal shows that notice and no password.</param>
public sealed record VirtualServerCapabilitiesDto(bool IsVirtualServer, IReadOnlyList<VirtualServerAction> Actions, bool SshKeyOnly = false)
{
    /// <summary>The answer for a service that is not an active virtual server: no card and no action.</summary>
    public static readonly VirtualServerCapabilitiesDto None = new(false, []);
}
