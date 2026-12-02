namespace Innovayse.Hostpanel.Domain.Provisioning.Enums;

/// <summary>A power action a client may run on their virtual server.</summary>
public enum VirtualServerPowerAction
{
    /// <summary>Power the server on.</summary>
    Start = 1,

    /// <summary>Power the server off.</summary>
    Stop = 2,

    /// <summary>Restart the server.</summary>
    Reboot = 3,
}
