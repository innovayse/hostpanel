using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Admin.Servers.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// Tests server connectivity through the installed panel plugin or virtual server plugin that serves the server's module; the host
/// talks to no control panel itself.
/// </summary>
public sealed class ServerConnectionTester : IServerConnectionTester
{
    /// <summary>Finds the installed plugin that serves a server module.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>Activates a panel or virtual server plugin and runs its connection test.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Initializes a new instance of the <see cref="ServerConnectionTester"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module.</param>
    /// <param name="caller">Activates a panel plugin and runs its connection test.</param>
    public ServerConnectionTester(IServerModulePluginResolver resolver, PanelPluginCaller caller)
    {
        _resolver = resolver;
        _caller = caller;
    }

    /// <summary>
    /// Tests connectivity to the server using its stored credentials.
    /// A module an installed panel plugin or virtual server plugin serves is tested through the plugin; any other module answers
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c>, as every provisioning call does.
    /// A panel plugin that serves the module wins over a virtual server plugin, as it does for every provisioning call.
    /// </summary>
    /// <param name="server">The server to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The connection result.</returns>
    public async Task<ServerConnectionTestResult> TestAsync(Server server, CancellationToken ct)
    {
        var panel = _resolver.Find(server.Module, PluginCapabilities.ProvisioningPanel);
        if (panel.Outcome is ServerModulePluginOutcome.Served)
        {
            return await TestPluginAsync<IProvisioningPanelPlugin>(
                panel.PluginId!, server, nameof(IProvisioningPanelPlugin.TestConnectionAsync),
                (plugin, context, token) => plugin.TestConnectionAsync(context, token), ct);
        }

        if (panel.Outcome is ServerModulePluginOutcome.Conflict)
        {
            return ServerConnectionTestResult.Failed(HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT);
        }

        var virtualServer = _resolver.Find(server.Module, PluginCapabilities.VirtualServer);
        if (virtualServer.Outcome is ServerModulePluginOutcome.Served)
        {
            return await TestPluginAsync<IVirtualServerPlugin>(
                virtualServer.PluginId!, server, nameof(IVirtualServerPlugin.TestServerConnectionAsync),
                (plugin, context, token) => plugin.TestServerConnectionAsync(context, token), ct);
        }

        if (virtualServer.Outcome is ServerModulePluginOutcome.Conflict)
        {
            return ServerConnectionTestResult.Failed(HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT);
        }

        var certificate = _resolver.Find(server.Module, PluginCapabilities.Certificate);
        if (certificate.Outcome is ServerModulePluginOutcome.Served)
        {
            return await TestPluginAsync<IProvisioningCertificatePlugin>(
                certificate.PluginId!, server, nameof(IProvisioningCertificatePlugin.TestServerConnectionAsync),
                (plugin, context, token) => plugin.TestServerConnectionAsync(context, token), ct);
        }

        if (certificate.Outcome is ServerModulePluginOutcome.Conflict)
        {
            return ServerConnectionTestResult.Failed(HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT);
        }

        var licence = _resolver.Find(server.Module, PluginCapabilities.Licence);
        if (licence.Outcome is ServerModulePluginOutcome.Served)
        {
            return await TestPluginAsync<ILicenceProviderPlugin>(
                licence.PluginId!, server, nameof(ILicenceProviderPlugin.TestLicenceConnectionAsync),
                (plugin, context, token) => plugin.TestLicenceConnectionAsync(context, token), ct);
        }

        if (licence.Outcome is ServerModulePluginOutcome.Conflict)
        {
            return ServerConnectionTestResult.Failed(HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT);
        }

        return ServerConnectionTestResult.Failed(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
    }

    /// <summary>
    /// Tests connectivity to a server through the plugin that serves its module, whichever contract it is. The one place a plugin's
    /// answer and its failures become a <see cref="ServerConnectionTestResult"/>.
    /// </summary>
    /// <typeparam name="TContract">The contract the plugin is activated as: the panel contract or the virtual server one.</typeparam>
    /// <param name="pluginId">The serving plugin.</param>
    /// <param name="server">The server to test; its stored password goes to the plugin with the other connection details.</param>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="test">The connection test on the activated plugin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The connection result; a plugin that is off, unconfigured or throwing is a failed test, never an exception.</returns>
    private async Task<ServerConnectionTestResult> TestPluginAsync<TContract>(
        string pluginId,
        Server server,
        string operation,
        Func<TContract, PanelTestConnectionContext, CancellationToken, Task<PanelConnectionTestResult>> test,
        CancellationToken ct)
        where TContract : class
    {
        var context = new PanelTestConnectionContext(server.ToConnection().ToPanelConnection(server.Password));
        try
        {
            var answer = await _caller.RunAsync<TContract, PanelConnectionTestResult>(
                pluginId, operation, (plugin, token) => test(plugin, context, token), ct);

            return answer.Outcome switch
            {
                PanelConnectionOutcome.Connected => ServerConnectionTestResult.Succeeded(answer.AccountCount, answer.Version),
                PanelConnectionOutcome.NotConfigured => ServerConnectionTestResult.Failed(HostpanelErrorCodes.SERVER_CONNECTION_NOT_CONFIGURED),
                PanelConnectionOutcome.CredentialsMissing => ServerConnectionTestResult.Failed(HostpanelErrorCodes.SERVER_CONNECTION_NO_API_KEY),
                PanelConnectionOutcome.AuthenticationFailed => ServerConnectionTestResult.Failed(HostpanelErrorCodes.SERVER_CONNECTION_AUTH_FAILED),
                _ => ServerConnectionTestResult.Failed(HostpanelErrorCodes.SERVER_CONNECTION_UNREACHABLE),
            };
        }
        catch (DomainRuleException ex) when (ex.Code is HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE)
        {
            return ServerConnectionTestResult.Failed(ex.Code);
        }
        catch (PanelPluginCallException ex)
        {
            // The caller logged the plugin and the exception type; the plugin's own text never reaches the administrator,
            // only the kind of failure it was, as a code the admin can act on.
            return ServerConnectionTestResult.Failed(ex.Failure switch
            {
                PanelPluginFailure.TimedOut => HostpanelErrorCodes.SERVER_CONNECTION_TIMED_OUT,
                PanelPluginFailure.TlsRejected => HostpanelErrorCodes.SERVER_CONNECTION_TLS_FAILED,
                _ => HostpanelErrorCodes.SERVER_CONNECTION_UNREACHABLE,
            });
        }
    }
}
