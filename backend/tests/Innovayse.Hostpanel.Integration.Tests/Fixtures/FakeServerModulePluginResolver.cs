using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// An <see cref="IServerModulePluginResolver"/> over the <see cref="FakeVirtualServerModules"/>: all are served by a virtual
/// server plugin, only the console one declares the console capability, only the power off one declares the force power off, only the SSH key one declares that it needs a key, and no module
/// is served by a hosting panel plugin. Every other module is served by nobody.
/// </summary>
public sealed class FakeServerModulePluginResolver : IServerModulePluginResolver
{
    /// <summary>The plugin id the fake answers for a served module.</summary>
    private const string PluginId = "fake-virtual-server-plugin";

    /// <inheritdoc/>
    public ServerModulePluginMatch Find(string module, string capability)
    {
        var served = capability switch
        {
            PluginCapabilities.VirtualServer => module is FakeVirtualServerModules.Plain or FakeVirtualServerModules.WithConsole
                or FakeVirtualServerModules.SshKeyRequired or FakeVirtualServerModules.WithForcePowerOff,
            PluginCapabilities.VirtualServerPowerOff => module is FakeVirtualServerModules.WithForcePowerOff,
            PluginCapabilities.VirtualServerConsole => module is FakeVirtualServerModules.WithConsole,
            PluginCapabilities.VirtualServerSshKeyRequired => module is FakeVirtualServerModules.SshKeyRequired,
            _ => false,
        };

        return served ? new ServerModulePluginMatch(ServerModulePluginOutcome.Served, PluginId) : new ServerModulePluginMatch(ServerModulePluginOutcome.NotServed, null);
    }
}
