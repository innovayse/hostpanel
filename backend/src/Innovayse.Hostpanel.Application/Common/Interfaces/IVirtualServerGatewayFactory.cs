using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Creates <see cref="IVirtualServerGateway"/> instances configured for a specific server, the way
/// <see cref="IProvisioningProviderFactory"/> does for hosting panels.
/// </summary>
public interface IVirtualServerGatewayFactory
{
    /// <summary>
    /// The server modules <see cref="CreateFor"/> can build a gateway for: the modules of installed virtual server plugins that are
    /// switched on and configured, so an order is never placed on a server whose plugin would only refuse it.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The module ids a gateway exists for, possibly none.</returns>
    public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct);

    /// <summary>Creates a gateway configured with the credentials and settings of the given server.</summary>
    /// <param name="server">The server to create the gateway for.</param>
    /// <returns>A configured <see cref="IVirtualServerGateway"/>.</returns>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with <c>PANEL_PLUGIN_CONFLICT</c> when two installed plugins serve the server's module, and with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when no installed virtual server plugin serves it.
    /// </exception>
    public IVirtualServerGateway CreateFor(ServerConnectionDto server);
}
