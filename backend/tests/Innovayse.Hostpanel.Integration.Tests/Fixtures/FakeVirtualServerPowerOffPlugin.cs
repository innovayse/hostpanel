using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// A <see cref="FakeVirtualServerPlugin"/> whose platform can cut a server's power at once: it answers
/// <see cref="FakeVirtualServerScript.PowerOff"/> of the call's server. The plugin that does not implement the capability is the plain
/// <see cref="FakeVirtualServerPlugin"/>, whose host can only stop a server gracefully.
/// </summary>
public sealed class FakeVirtualServerPowerOffPlugin : FakeVirtualServerPlugin, IVirtualServerPowerOffPlugin
{
    /// <summary>Initializes the plugin the way the activator does.</summary>
    /// <param name="configuration">The plugin's own configuration, which the activator hands every plugin; unused here.</param>
    /// <param name="transport">The host's transport, which a real plugin reaches its platform through; unused here.</param>
    public FakeVirtualServerPowerOffPlugin(IConfiguration configuration, IPanelTransport transport)
        : base(configuration, transport)
    {
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> PowerOffServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.PowerOff);
    }
}
