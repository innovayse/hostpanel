using System.Collections.Concurrent;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// What a <see cref="FakeVirtualServerPlugin"/> answers per operation and what it received. The host builds a new plugin instance for
/// every call, so the script lives outside it, found by the name of the server the call is for: a test names its server uniquely and
/// registers a script under that name with <see cref="Register"/>. Each operation has its own answer, so a test scripts success,
/// already done, not found, refused, not supported or a throw for exactly the operation it exercises.
/// </summary>
public sealed class FakeVirtualServerScript
{
    /// <summary>The scripts of the running tests, by server name.</summary>
    private static readonly ConcurrentDictionary<string, FakeVirtualServerScript> Scripts = new(StringComparer.Ordinal);

    /// <summary>Every context the plugin received, in order, whichever operation it was.</summary>
    private readonly ConcurrentQueue<object> _received = new();

    /// <summary>Gets or sets what the create operation answers.</summary>
    public ValueResult<VirtualServerInstance, PanelRefusalReason> Create { get; set; } =
        ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(new VirtualServerInstance("vm-1", "203.0.113.50", null, null));

    /// <summary>Gets or sets what the suspend operation answers.</summary>
    public PanelActionResult Suspend { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the unsuspend operation answers.</summary>
    public PanelActionResult Unsuspend { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the terminate operation answers.</summary>
    public PanelActionResult Terminate { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the scheduled terminate operation answers; by default the platform scheduled the removal for a month after the seed moment.</summary>
    public ValueResult<VirtualServerTermination, PanelRefusalReason> ScheduledTerminate { get; set; } =
        ValueResult<VirtualServerTermination, PanelRefusalReason>.Done(new VirtualServerTermination(TestMoments.Seeded.AddMonths(1)));

    /// <summary>Gets or sets what the change plan operation answers.</summary>
    public PanelActionResult ChangePlan { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the connection test operation answers.</summary>
    public PanelConnectionTestResult Test { get; set; } = PanelConnectionTestResult.Connected("9.8.7", 12);

    /// <summary>Gets or sets what the start operation answers.</summary>
    public PanelActionResult Start { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the stop operation answers.</summary>
    public PanelActionResult Stop { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the reboot operation answers.</summary>
    public PanelActionResult Reboot { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the force power off operation answers.</summary>
    public PanelActionResult PowerOff { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what the rebuild operation answers; by default the platform applied the password it was sent.</summary>
    public ValueResult<VirtualServerRootPassword, PanelRefusalReason> Rebuild { get; set; } =
        ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null));

    /// <summary>Gets or sets what the root password reset answers; by default the platform applied the password it was sent.</summary>
    public ValueResult<VirtualServerRootPassword, PanelRefusalReason> ResetPassword { get; set; } =
        ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null));

    /// <summary>Gets or sets what the console operation answers; by default an https address that expires in ten minutes.</summary>
    public ValueResult<VirtualServerConsole, PanelRefusalReason> Console { get; set; } =
        ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(new VirtualServerConsole("https://console.example.test/session/abc", TestMoments.Present().AddMinutes(10)));

    /// <summary>Gets or sets what the usage operation answers.</summary>
    public ValueResult<VirtualServerUsage, PanelRefusalReason> Usage { get; set; } =
        ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(VirtualServerPowerState.Running, 12.5, 1024, 2048, 10, 100, 5, 500, TestMoments.Seeded));

    /// <summary>Gets or sets what the image list answers.</summary>
    public ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason> Images { get; set; } =
        ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Done(
            [new VirtualServerImage("img-ubuntu", "Ubuntu 24.04"), new VirtualServerImage("img-debian", "Debian 12")]);

    /// <summary>Gets or sets what the plan list answers.</summary>
    public ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason> Plans { get; set; } =
        ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done(
            [new VirtualServerPlan("Small", 1, 1024L * 1024 * 1024, 20L * 1024 * 1024 * 1024), new VirtualServerPlan("Large", null, null, null)]);

    /// <summary>Gets or sets what the location list answers.</summary>
    public ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason> Locations { get; set; } =
        ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>.Done(
            [new VirtualServerLocation("eu-1", "Frankfurt, DE", "DE", "Frankfurt", ["Small"]), new VirtualServerLocation("us-1", "Newark, US", null, null, null)]);

    /// <summary>
    /// Gets or sets the pages the server listing answers: the first page for no cursor and page <c>n</c> for the cursor <c>n</c>, which
    /// a page names in its own next cursor. By default the platform holds no server.
    /// </summary>
    public IReadOnlyList<PanelAccountListResult> ServerPages { get; set; } = [PanelAccountListResult.Page([], null)];

    /// <summary>Gets or sets what every operation throws instead of answering, when set.</summary>
    public Exception? Throw { get; set; }

    /// <summary>Gets every context the plugin received, in order.</summary>
    public IReadOnlyCollection<object> Received => _received;

    /// <summary>Registers a script under a server name, so a plugin call for that server finds it.</summary>
    /// <param name="serverName">The test's unique server name.</param>
    /// <returns>The new script, to be filled in by the test.</returns>
    public static FakeVirtualServerScript Register(string serverName)
    {
        var script = new FakeVirtualServerScript();
        Scripts[serverName] = script;
        return script;
    }

    /// <summary>Finds the script of the server a plugin call is for.</summary>
    /// <param name="server">The connection the plugin received.</param>
    /// <returns>The script registered for the server's name.</returns>
    internal static FakeVirtualServerScript For(PanelServerConnection server)
    {
        return Scripts[server.Name];
    }

    /// <summary>Records a received context and throws the scripted exception, if any.</summary>
    /// <param name="context">The context the plugin received.</param>
    internal void Note(object context)
    {
        _received.Enqueue(context);
        if (Throw is not null)
        {
            throw Throw;
        }
    }
}
