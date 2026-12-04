using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

namespace Innovayse.Hostpanel.API.Extensions;

/// <summary>Names a <see cref="VirtualServerAction"/> the way the portal's API does: the wire format is the API's business, and the enum never leaves the backend in that form.</summary>
public static class VirtualServerActionExtensions
{
    /// <summary>Gives the wire name of an action, the route segment the portal calls it by.</summary>
    /// <param name="action">The action to name.</param>
    /// <returns>The lower-case, hyphenated name: <c>start</c>, <c>stop</c>, <c>reboot</c>, <c>rebuild</c>, <c>root-password</c>, <c>console</c>, <c>usage</c> or <c>force-power-off</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="action"/> is a value the API does not know.</exception>
    public static string ToWire(this VirtualServerAction action)
    {
        return action switch
        {
            VirtualServerAction.Start => "start",
            VirtualServerAction.Stop => "stop",
            VirtualServerAction.Reboot => "reboot",
            VirtualServerAction.Rebuild => "rebuild",
            VirtualServerAction.ResetRootPassword => "root-password",
            VirtualServerAction.Console => "console",
            VirtualServerAction.Usage => "usage",
            VirtualServerAction.ForcePowerOff => "force-power-off",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "The API does not know this virtual server action."),
        };
    }
}
