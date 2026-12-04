using System.Collections.Concurrent;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// What a <see cref="FakeLicencePlugin"/> answers per operation and what it received. The host builds a new plugin instance for every
/// call, so the script lives outside it, found by the name of the server the call is for: a test names its server uniquely and
/// registers a script under that name with <see cref="Register"/>.
/// </summary>
public sealed class FakeLicenceScript
{
    /// <summary>The scripts of the running tests, by server name.</summary>
    private static readonly ConcurrentDictionary<string, FakeLicenceScript> Scripts = new(StringComparer.Ordinal);

    /// <summary>Every context the plugin received, in order, whichever operation it was.</summary>
    private readonly ConcurrentQueue<object> _received = new();

    /// <summary>Gets or sets what issuing a licence answers.</summary>
    public ValueResult<LicenceDetails, PanelRefusalReason> Issue { get; set; } =
        ValueResult<LicenceDetails, PanelRefusalReason>.Done(Details("lic-1", "93.184.216.10", LicenceStatus.Active));

    /// <summary>Gets or sets what reading a licence answers.</summary>
    public ValueResult<LicenceDetails, PanelRefusalReason> Get { get; set; } =
        ValueResult<LicenceDetails, PanelRefusalReason>.Done(Details("lic-1", "93.184.216.10", LicenceStatus.Active));

    /// <summary>Gets or sets what moving a licence answers.</summary>
    public ValueResult<LicenceDetails, PanelRefusalReason> Rebind { get; set; } =
        ValueResult<LicenceDetails, PanelRefusalReason>.Done(Details("lic-1", "93.184.216.20", LicenceStatus.Active));

    /// <summary>Gets or sets what suspending a licence answers.</summary>
    public PanelActionResult Suspend { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what unsuspending a licence answers.</summary>
    public PanelActionResult Unsuspend { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what cancelling a licence answers.</summary>
    public PanelActionResult Cancel { get; set; } = PanelActionResult.Done();

    /// <summary>Gets or sets what listing the vendor's products answers.</summary>
    public ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason> Products { get; set; } =
        ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>.Done(
            [new LicenceProduct("vendor-solo", "Vendor Solo", [LicenceBindingKind.IpAddress])]);

    /// <summary>Gets or sets what the connection test answers.</summary>
    public PanelConnectionTestResult Test { get; set; } = PanelConnectionTestResult.Connected("1.0", 1);

    /// <summary>Gets or sets an exception every call throws, as a vendor that cannot be reached; <see langword="null"/> for none.</summary>
    public Exception? Throw { get; set; }

    /// <summary>Gets every context the plugin received, in order.</summary>
    public IReadOnlyCollection<object> Received => _received;

    /// <summary>Builds the licence a plugin answers.</summary>
    /// <param name="reference">The vendor's reference.</param>
    /// <param name="address">The address the licence is bound to.</param>
    /// <param name="status">The state the vendor reports.</param>
    /// <returns>The licence, with a key the host must never pass on.</returns>
    public static LicenceDetails Details(string reference, string address, LicenceStatus status)
    {
        return new LicenceDetails(reference, "vendor-solo", new LicenceBinding(LicenceBindingKind.IpAddress, address), status)
        {
            LicenceKey = "SECRET-LICENCE-KEY",
        };
    }

    /// <summary>Registers a script under a server name, so a plugin call for that server finds it.</summary>
    /// <param name="serverName">The test's unique server name.</param>
    /// <returns>The new script, to be filled in by the test.</returns>
    public static FakeLicenceScript Register(string serverName)
    {
        var script = new FakeLicenceScript();
        Scripts[serverName] = script;
        return script;
    }

    /// <summary>Finds the script of a server by its name.</summary>
    /// <param name="serverName">The server's name.</param>
    /// <returns>The script.</returns>
    public static FakeLicenceScript Of(string serverName)
    {
        return Scripts[serverName];
    }

    /// <summary>Finds the script of the server a plugin call is for.</summary>
    /// <param name="server">The connection the plugin received.</param>
    /// <returns>The script.</returns>
    internal static FakeLicenceScript For(PanelServerConnection server)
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
