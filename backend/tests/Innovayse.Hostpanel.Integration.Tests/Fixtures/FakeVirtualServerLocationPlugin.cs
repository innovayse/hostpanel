using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// A <see cref="FakeVirtualServerPlugin"/> that also lists the locations its platform offers, from the
/// <see cref="FakeVirtualServerScript.Locations"/> of the call's server. The plugin that does not implement the catalogue is the plain
/// <see cref="FakeVirtualServerPlugin"/>, which a host answers <see cref="PanelOperationOutcome.NotSupported"/>.
/// </summary>
public sealed class FakeVirtualServerLocationPlugin : FakeVirtualServerPlugin, IVirtualServerLocationPlugin
{
    /// <summary>Initializes the plugin the way the activator does.</summary>
    /// <param name="configuration">The plugin's own configuration, which the activator hands every plugin; unused here.</param>
    /// <param name="transport">The host's transport, which a real plugin reaches its platform through; unused here.</param>
    public FakeVirtualServerLocationPlugin(IConfiguration configuration, IPanelTransport transport)
        : base(configuration, transport)
    {
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>> ListLocationsAsync(VirtualServerCatalogContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Locations);
    }
}
