using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>Creates <see cref="ICertificateGateway"/> instances for an authority account, the way <see cref="IVirtualServerGatewayFactory"/> does for platforms.</summary>
public interface ICertificateGatewayFactory
{
    /// <summary>The server modules of installed certificate plugins that are switched on and configured.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The module ids a gateway exists for, possibly none.</returns>
    public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct);

    /// <summary>Tells whether exactly one installed certificate plugin serves the server's module.</summary>
    /// <param name="server">The server.</param>
    /// <returns><see langword="true"/> when the server is an authority account.</returns>
    public bool IsCertificateServer(ServerConnectionDto server);

    /// <summary>Creates a gateway for the server.</summary>
    /// <param name="server">The authority account.</param>
    /// <returns>The gateway.</returns>
    /// <exception cref="Domain.DomainRuleException">
    /// Thrown with <c>PANEL_PLUGIN_CONFLICT</c> when two installed plugins serve the module, and with <c>PANEL_PLUGIN_UNAVAILABLE</c>
    /// when no installed certificate plugin serves it.
    /// </exception>
    public ICertificateGateway CreateFor(ServerConnectionDto server);

    /// <summary>
    /// Tells whether the plugin serving an authority account declares that its authority can revoke an issued certificate. The host
    /// offers revoke, and revokes on termination, only for such a plugin; for any other a certificate is only ever cancelled.
    /// </summary>
    /// <param name="server">The authority account.</param>
    /// <returns><see langword="true"/> when exactly one installed plugin serves the account and it declares revoke.</returns>
    public bool CanRevoke(ServerConnectionDto server);
}
