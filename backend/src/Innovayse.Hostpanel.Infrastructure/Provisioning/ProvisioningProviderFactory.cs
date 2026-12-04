using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;
using Innovayse.Hostpanel.Infrastructure.Provisioning.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// Creates <see cref="IProvisioningProvider"/> instances configured for a specific server.
/// Resolves the provider from the server's <see cref="ServerConnectionDto.Module"/>: the installed panel plugin that serves the
/// module. The host provisions no control panel itself, so a module no plugin serves is a panel that is not available.
/// </summary>
public sealed class ProvisioningProviderFactory : IProvisioningProviderFactory
{
    /// <summary>Factory for creating typed loggers for each provider.</summary>
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>Provisioning behaviour switches, notably the development fake-provider flag.</summary>
    private readonly IOptions<ProvisioningOptions> _options;

    /// <summary>Finds the installed plugin that serves a server module.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>Registry of loaded plugins, read for the panel plugins a new order may use.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Tells which panel plugins are switched on and configured.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Runs the calls of a panel plugin provider.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Builds the connection a panel plugin receives.</summary>
    private readonly PanelConnectionReader _connections;

    /// <summary>Gives a plugin the opaque reference it sees for a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>Initializes a new instance of the <see cref="ProvisioningProviderFactory"/> class.</summary>
    /// <param name="loggerFactory">Factory for creating typed loggers for each provider.</param>
    /// <param name="options">Provisioning behaviour switches, notably the development fake-provider flag.</param>
    /// <param name="resolver">Finds the installed plugin that serves a server module.</param>
    /// <param name="registry">Registry of loaded plugins, read for the panel plugins a new order may use.</param>
    /// <param name="activator">Tells which panel plugins are switched on and configured.</param>
    /// <param name="caller">Runs the calls of a panel plugin provider.</param>
    /// <param name="connections">Builds the connection a panel plugin receives.</param>
    /// <param name="references">Gives a plugin the opaque reference it sees for a client.</param>
    public ProvisioningProviderFactory(
        ILoggerFactory loggerFactory,
        IOptions<ProvisioningOptions> options,
        IServerModulePluginResolver resolver,
        PluginRegistry registry,
        PluginActivator activator,
        PanelPluginCaller caller,
        PanelConnectionReader connections,
        IPluginReferences references)
    {
        _loggerFactory = loggerFactory;
        _options = options;
        _resolver = resolver;
        _registry = registry;
        _activator = activator;
        _caller = caller;
        _connections = connections;
        _references = references;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// With the development fake provider on, the <see cref="ServerModules.Sandbox"/> stand-in the seeded servers carry. Otherwise
    /// the modules of the panel plugins that activate now (switched on and configured): an order is never placed on a server whose
    /// plugin would only refuse it.
    /// </remarks>
    public async Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct)
    {
        if (_options.Value.UseFakeProvider)
        {
            return Array.AsReadOnly<string>([ServerModules.Sandbox]);
        }

        var modules = new List<string>();
        foreach (var plugin in _registry.OfType(PluginType.Provisioning).Where(p => p.Manifest.Declares(PluginCapabilities.ProvisioningPanel)))
        {
            var prepared = await _activator.PrepareAsync<IProvisioningPanelPlugin>(plugin, ct);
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

    /// <summary>
    /// Creates a provisioning provider configured with the credentials of the given server.
    /// </summary>
    /// <param name="server">The server to create the provider for.</param>
    /// <returns>A configured <see cref="IProvisioningProvider"/>.</returns>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_PLUGIN_CONFLICT</c> when two installed plugins serve the module, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when
    /// no installed plugin serves it.
    /// </exception>
    public IProvisioningProvider CreateFor(ServerConnectionDto server)
    {
        // Development short-circuit: with no live control panel to call, return the in-process
        // no-op provider so the setup flow completes. Guarded by config that defaults off, so a
        // real environment never reaches this and always builds a provider that provisions for
        // real. Server selection still ran before this, so the flow is exercised end to end bar
        // the outbound HTTP call itself.
        if (_options.Value.UseFakeProvider)
        {
            return new DevelopmentProvisioningProvider(
                _loggerFactory.CreateLogger<DevelopmentProvisioningProvider>());
        }

        // The installed plugin that owns the module serves it; the server's stored credentials and references are handed to it.
        var match = _resolver.Find(server.Module, PluginCapabilities.ProvisioningPanel);
        switch (match.Outcome)
        {
            case ServerModulePluginOutcome.Served:
                return new PanelPluginProvisioningProvider(
                    match.PluginId!, server, _caller, _connections, _references,
                    _loggerFactory.CreateLogger<PanelPluginProvisioningProvider>());
            case ServerModulePluginOutcome.Conflict:
                throw new DomainRuleException(
                    HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT, $"More than one installed plugin serves the module '{server.Module}'.");
        }

        // The host provisions no panel itself: a module no installed plugin serves is a panel that is not available, answered
        // like a plugin that is off.
        throw new DomainRuleException(
            HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE, $"No installed plugin serves the module '{server.Module}'.");
    }
}
