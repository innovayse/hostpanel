using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>Creates the <see cref="ILicenceGateway"/> for a server whose module a licence provider plugin serves.</summary>
public interface ILicenceGatewayFactory
{
    /// <summary>Lists the server modules the installed, switched on and configured licence provider plugins serve.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The module ids a gateway can be created for.</returns>
    public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct);

    /// <summary>Creates the gateway for one server.</summary>
    /// <param name="server">The reseller account the calls are made for.</param>
    /// <returns>The gateway.</returns>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">Thrown with <c>PANEL_PLUGIN_UNAVAILABLE</c> or <c>PANEL_PLUGIN_CONFLICT</c> when no or more than one plugin serves the module.</exception>
    public ILicenceGateway CreateFor(ServerConnectionDto server);
}
