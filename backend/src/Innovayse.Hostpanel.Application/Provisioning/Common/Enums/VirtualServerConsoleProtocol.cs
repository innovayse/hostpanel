namespace Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

/// <summary>How the endpoint of a console is reached; answered by name, so the portal can say which client to open.</summary>
public enum VirtualServerConsoleProtocol
{
    /// <summary>A VNC (RFB) server.</summary>
    Vnc = 1,

    /// <summary>A serial console reached over a raw TCP or telnet connection.</summary>
    Serial = 2,

    /// <summary>A web console reached over HTTPS at the host and port.</summary>
    Web = 3,
}
