namespace Innovayse.Hostpanel.Domain.Provisioning.Enums;

/// <summary>The power and lifecycle state a virtual server platform reports for a server.</summary>
public enum VirtualServerState
{
    /// <summary>The server is powered on.</summary>
    Running = 1,

    /// <summary>The server is powered off.</summary>
    Stopped = 2,

    /// <summary>The platform has suspended the server.</summary>
    Suspended = 3,

    /// <summary>The server is still being created or rebuilt.</summary>
    Provisioning = 4,
}
