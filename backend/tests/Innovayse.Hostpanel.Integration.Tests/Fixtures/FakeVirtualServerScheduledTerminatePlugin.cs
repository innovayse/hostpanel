using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// A <see cref="FakeVirtualServerPlugin"/> whose platform removes a terminated server later: it answers the terminate with
/// <see cref="FakeVirtualServerScript.ScheduledTerminate"/> of the call's server. The plugin that does not implement the scheduled
/// terminate is the plain <see cref="FakeVirtualServerPlugin"/>, which a host terminates with <c>TerminateServerAsync</c>.
/// </summary>
public sealed class FakeVirtualServerScheduledTerminatePlugin : FakeVirtualServerPlugin, IVirtualServerScheduledTerminatePlugin
{
    /// <summary>Initializes the plugin the way the activator does.</summary>
    /// <param name="configuration">The plugin's own configuration, which the activator hands every plugin; unused here.</param>
    /// <param name="transport">The host's transport, which a real plugin reaches its platform through; unused here.</param>
    public FakeVirtualServerScheduledTerminatePlugin(IConfiguration configuration, IPanelTransport transport)
        : base(configuration, transport)
    {
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerTermination, PanelRefusalReason>> TerminateOrScheduleServerAsync(PanelTerminateContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.ScheduledTerminate);
    }
}
