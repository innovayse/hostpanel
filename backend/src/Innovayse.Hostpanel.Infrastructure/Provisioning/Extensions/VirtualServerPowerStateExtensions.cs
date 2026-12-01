using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning.Extensions;

/// <summary>Maps what a virtual server plugin reports about a server's power to the host's own state.</summary>
public static class VirtualServerPowerStateExtensions
{
    /// <summary>Maps the state a virtual server plugin reports to the host's own.</summary>
    /// <param name="state">The state the plugin reported, or <see langword="null"/> when it reported none.</param>
    /// <returns>
    /// The host's state, or <see langword="null"/> when the plugin reported none or a value the host does not know (one a newer SDK
    /// adds): a reading is still worth showing without it, so an unknown state is never an error.
    /// </returns>
    public static VirtualServerState? ToVirtualServerState(this VirtualServerPowerState? state)
    {
        return state switch
        {
            VirtualServerPowerState.Running => VirtualServerState.Running,
            VirtualServerPowerState.Stopped => VirtualServerState.Stopped,
            VirtualServerPowerState.Suspended => VirtualServerState.Suspended,
            VirtualServerPowerState.Provisioning => VirtualServerState.Provisioning,
            _ => null,
        };
    }
}
