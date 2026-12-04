namespace Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

/// <summary>
/// What a client may do with their virtual server. The capability answer lists the actions the plugin supports and the service's state
/// allows; the API layer turns each into the route segment the portal uses.
/// </summary>
public enum VirtualServerAction
{
    /// <summary>Power the server on.</summary>
    Start = 1,

    /// <summary>Shut the server down gracefully.</summary>
    Stop = 2,

    /// <summary>Restart the server.</summary>
    Reboot = 3,

    /// <summary>Reinstall the server from an image, erasing its disk.</summary>
    Rebuild = 4,

    /// <summary>Set a new root password.</summary>
    ResetRootPassword = 5,

    /// <summary>Open the server's web console.</summary>
    Console = 6,

    /// <summary>Read the server's state and resource use.</summary>
    Usage = 7,

    /// <summary>Cut the server's power at once, without a guest shutdown. Offered only when the plugin supports it and the product allows it.</summary>
    ForcePowerOff = 8,
}
