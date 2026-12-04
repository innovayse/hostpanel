namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>The server modules the virtual server use case tests seed servers on, and which of them a <see cref="FakeServerModulePluginResolver"/> serves.</summary>
public static class FakeVirtualServerModules
{
    /// <summary>A module served by a virtual server plugin that does not declare the console capability.</summary>
    public const string Plain = "fake-vps";

    /// <summary>A module served by a virtual server plugin that declares the console capability.</summary>
    public const string WithConsole = "fake-vps-console";

    /// <summary>A module served by a virtual server plugin that declares the force power off capability.</summary>
    public const string WithForcePowerOff = "fake-vps-poweroff";

    /// <summary>A module served by a virtual server plugin that declares it creates servers only with an SSH public key.</summary>
    public const string SshKeyRequired = "fake-vps-ssh";
}
