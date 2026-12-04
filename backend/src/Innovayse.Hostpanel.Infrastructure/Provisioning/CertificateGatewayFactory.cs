using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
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
/// Creates <see cref="ICertificateGateway"/> instances for an authority account: the installed certificate plugin that serves the
/// server's <see cref="ServerConnectionDto.Module"/>, found through <see cref="IServerModulePluginResolver"/>. There is no built in
/// authority to fall back to, so a module no plugin serves is unavailable.
/// </summary>
public sealed class CertificateGatewayFactory : ICertificateGatewayFactory
{
    /// <summary>Finds the installed plugin that serves a server module.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>Registry of loaded plugins, read for the certificate plugins an order may use.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Tells which certificate plugins are switched on and configured.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Runs the calls of a gateway.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Builds the connection a plugin receives.</summary>
    private readonly PanelConnectionReader _connections;

    /// <summary>Gives a plugin the opaque reference it sees for a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>Factory for the typed logger of each gateway.</summary>
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>Initializes a new instance of the <see cref="CertificateGatewayFactory"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module.</param>
    /// <param name="registry">Registry of loaded plugins.</param>
    /// <param name="activator">Tells which certificate plugins are switched on and configured.</param>
    /// <param name="caller">Runs the calls of a gateway.</param>
    /// <param name="connections">Builds the connection a plugin receives.</param>
    /// <param name="references">Gives a plugin the opaque reference it sees for a client.</param>
    /// <param name="loggerFactory">Factory for the typed logger of each gateway.</param>
    public CertificateGatewayFactory(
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
        foreach (var plugin in _registry.OfType(PluginType.Provisioning).Where(p => p.Manifest.Declares(PluginCapabilities.Certificate)))
        {
            var prepared = await _activator.PrepareAsync<IProvisioningCertificatePlugin>(plugin, ct);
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
    public bool IsCertificateServer(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return _resolver.Find(server.Module, PluginCapabilities.Certificate).Outcome is ServerModulePluginOutcome.Served;
    }

    /// <inheritdoc/>
    public bool CanRevoke(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        var match = _resolver.Find(server.Module, PluginCapabilities.Certificate);
        return match.Outcome is ServerModulePluginOutcome.Served
            && _registry.Find(match.PluginId!)?.Manifest.Declares(PluginCapabilities.CertificateRevoke) == true;
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_PLUGIN_CONFLICT</c> when two installed plugins serve the module, and with <c>PANEL_PLUGIN_UNAVAILABLE</c>
    /// when no installed certificate plugin serves it.
    /// </exception>
    public ICertificateGateway CreateFor(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        var match = _resolver.Find(server.Module, PluginCapabilities.Certificate);
        return match.Outcome switch
        {
            ServerModulePluginOutcome.Served => new PanelPluginCertificateGateway(
                match.PluginId!, server, _caller, _connections, _references, _loggerFactory.CreateLogger<PanelPluginCertificateGateway>()),
            ServerModulePluginOutcome.Conflict => throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT, $"More than one installed plugin serves the module '{server.Module}'."),
            _ => throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE, $"No installed certificate plugin serves the module '{server.Module}'."),
        };
    }
}
