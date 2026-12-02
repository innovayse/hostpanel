using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// Creates <see cref="IVirtualServerGateway"/> instances configured for a specific server: the installed virtual server plugin that
/// serves the server's <see cref="ServerConnectionDto.Module"/>, found through <see cref="IServerModulePluginResolver"/>. Unlike
/// <see cref="ProvisioningProviderFactory"/> it has no built in platform to fall back to, so a module no plugin serves is unavailable.
/// </summary>
public sealed class VirtualServerGatewayFactory : IVirtualServerGatewayFactory
{
    /// <summary>Finds the installed plugin that serves a server module.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>Registry of loaded plugins, read for the virtual server plugins a new order may use.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Tells which virtual server plugins are switched on and configured.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Runs the calls of a virtual server gateway.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Builds the connection a virtual server plugin receives.</summary>
    private readonly PanelConnectionReader _connections;

    /// <summary>Gives a plugin the opaque reference it sees for a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>The clock a gateway judges a console address's expiry against.</summary>
    private readonly IClock _clock;

    /// <summary>Factory for the typed logger of each gateway.</summary>
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>Initializes a new instance of the <see cref="VirtualServerGatewayFactory"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module.</param>
    /// <param name="registry">Registry of loaded plugins, read for the virtual server plugins a new order may use.</param>
    /// <param name="activator">Tells which virtual server plugins are switched on and configured.</param>
    /// <param name="caller">Runs the calls of a virtual server gateway.</param>
    /// <param name="connections">Builds the connection a virtual server plugin receives.</param>
    /// <param name="references">Gives a plugin the opaque reference it sees for a client.</param>
    /// <param name="clock">The clock a gateway judges a console address's expiry against.</param>
    /// <param name="loggerFactory">Factory for the typed logger of each gateway.</param>
    public VirtualServerGatewayFactory(
        IServerModulePluginResolver resolver,
        PluginRegistry registry,
        PluginActivator activator,
        PanelPluginCaller caller,
        PanelConnectionReader connections,
        IPluginReferences references,
        IClock clock,
        ILoggerFactory loggerFactory)
    {
        _resolver = resolver;
        _registry = registry;
        _activator = activator;
        _caller = caller;
        _connections = connections;
        _references = references;
        _clock = clock;
        _loggerFactory = loggerFactory;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The modules of the virtual server plugins that activate now (switched on and configured): an order is never placed on a server
    /// whose plugin would only refuse it.
    /// </remarks>
    public async Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct)
    {
        var modules = new List<string>();
        foreach (var plugin in _registry.OfType(PluginType.Provisioning).Where(p => p.Manifest.Declares(PluginCapabilities.VirtualServer)))
        {
            var prepared = await _activator.PrepareAsync<IVirtualServerPlugin>(plugin, ct);
            if (prepared.Outcome is PluginActivationOutcome.Activated)
            {
                foreach (var id in plugin.Manifest.ServerModules.Where(id => !modules.Any(known => ServerModules.Same(known, id))).ToList())
                {
                    modules.Add(id);
                }
            }
        }

        return modules;
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_PLUGIN_CONFLICT</c> when two installed plugins serve the module, and with <c>PANEL_PLUGIN_UNAVAILABLE</c>
    /// when no installed virtual server plugin serves it.
    /// </exception>
    public IVirtualServerGateway CreateFor(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        var match = _resolver.Find(server.Module, PluginCapabilities.VirtualServer);
        return match.Outcome switch
        {
            ServerModulePluginOutcome.Served => new PanelPluginVirtualServerGateway(
                match.PluginId!, server, _caller, _connections, _references, _clock,
                _loggerFactory.CreateLogger<PanelPluginVirtualServerGateway>()),
            ServerModulePluginOutcome.Conflict => throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT, $"More than one installed plugin serves the module '{server.Module}'."),
            _ => throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE, $"No installed virtual server plugin serves the module '{server.Module}'."),
        };
    }
}
