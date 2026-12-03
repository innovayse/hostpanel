namespace Innovayse.Hostpanel.Domain.Provisioning.Enums;

/// <summary>A power action a client may run on their virtual server.</summary>
public enum VirtualServerPowerAction
{
    /// <summary>Power the server on.</summary>
    Start = 1,

    /// <summary>Shut the server down gracefully, letting the guest stop its services.</summary>
    Stop = 2,

    /// <summary>Restart the server.</summary>
    Reboot = 3,

    /// <summary>Cut the server's power at once, without a guest shutdown.</summary>
    ForcePowerOff = 4,
}
