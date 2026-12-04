using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Manifest;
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
/// Creates the <see cref="ILicenceGateway"/> for a server through the installed licence provider plugin that serves its module,
/// exactly as <see cref="VirtualServerGatewayFactory"/> does for a virtual server platform.
/// </summary>
public sealed class LicenceGatewayFactory : ILicenceGatewayFactory
{
    /// <summary>Finds the installed plugin that serves a server module for a capability.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>The installed plugins.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Prepares a plugin for a call.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Activates the plugin and runs one call on it.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Builds the connection the plugin receives.</summary>
    private readonly PanelConnectionReader _connections;

    /// <summary>Gives the plugin the opaque reference it sees for a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>Creates the gateway's logger.</summary>
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>Initializes a new instance of the <see cref="LicenceGatewayFactory"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module for a capability.</param>
    /// <param name="registry">The installed plugins.</param>
    /// <param name="activator">Prepares a plugin for a call.</param>
    /// <param name="caller">Activates the plugin and runs one call on it.</param>
    /// <param name="connections">Builds the connection the plugin receives.</param>
    /// <param name="references">Gives the plugin the opaque reference it sees for a client.</param>
    /// <param name="loggerFactory">Creates the gateway's logger.</param>
    public LicenceGatewayFactory(
        IServerModulePluginResolver resolver,
        PluginRegistry registry,
        PluginActivator activator,
        PanelPluginCaller caller,
        PanelConnectionReader connections,
        IPluginReferences references,
        ILoggerFactory loggerFactory)
    {
        _resolver = resolver;
        _registry = registry;
        _activator = activator;
        _caller = caller;
        _connections = connections;
        _references = references;
        _loggerFactory = loggerFactory;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct)
    {
        var modules = new List<string>();
        foreach (var plugin in _registry.OfType(PluginType.Provisioning).Where(p => p.Manifest.Declares(PluginCapabilities.Licence)))
        {
            var prepared = await _activator.PrepareAsync<ILicenceProviderPlugin>(plugin, ct);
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
    public ILicenceGateway CreateFor(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        var match = _resolver.Find(server.Module, PluginCapabilities.Licence);
        return match.Outcome switch
        {
            ServerModulePluginOutcome.Served => new PanelPluginLicenceGateway(
                match.PluginId!, server, _caller, _connections, _references, _loggerFactory.CreateLogger<PanelPluginLicenceGateway>()),
            ServerModulePluginOutcome.Conflict => throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT, $"More than one installed plugin serves the module '{server.Module}'."),
            _ => throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE, $"No installed licence plugin serves the module '{server.Module}'."),
        };
    }
}
