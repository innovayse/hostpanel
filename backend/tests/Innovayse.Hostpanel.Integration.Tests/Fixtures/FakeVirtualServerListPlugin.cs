using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// A <see cref="FakeVirtualServerPlugin"/> that also lists the servers its platform holds, page by page, from the
/// <see cref="FakeVirtualServerScript.ServerPages"/> of the call's server. The plugin that does not implement the listing is the plain
/// <see cref="FakeVirtualServerPlugin"/>, which a host answers <see cref="PanelOperationOutcome.NotSupported"/>.
/// </summary>
public sealed class FakeVirtualServerListPlugin : FakeVirtualServerPlugin, IVirtualServerListPlugin
{
    /// <summary>Initializes the plugin the way the activator does.</summary>
    /// <param name="configuration">The plugin's own configuration, which the activator hands every plugin; unused here.</param>
    /// <param name="transport">The host's transport, which a real plugin reaches its platform through; unused here.</param>
    public FakeVirtualServerListPlugin(IConfiguration configuration, IPanelTransport transport)
        : base(configuration, transport)
    {
    }

    /// <inheritdoc/>
    public Task<PanelAccountListResult> ListServersAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        var index = context.Cursor is null ? 0 : int.Parse(context.Cursor, System.Globalization.CultureInfo.InvariantCulture);
        return Task.FromResult(script.ServerPages[index]);
    }
}
