using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// A virtual server plugin that answers what the <see cref="FakeVirtualServerScript"/> of the call's server says for the operations
/// the host provisions with, and answers <see cref="PanelOperationOutcome.NotSupported"/> for the rest. Built by the activator like a
/// real plugin: it asks for its own configuration and for the host's <see cref="IPanelTransport"/>.
/// </summary>
public class FakeVirtualServerPlugin : IVirtualServerPlugin
{
    /// <summary>Initializes the plugin the way the activator does.</summary>
    /// <param name="configuration">The plugin's own configuration, which the activator hands every plugin; unused here.</param>
    /// <param name="transport">The host's transport, which a real plugin reaches its platform through; unused here.</param>
    public FakeVirtualServerPlugin(IConfiguration configuration, IPanelTransport transport)
    {
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateServerAsync(VirtualServerCreateContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Create);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendServerAsync(PanelSuspendContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Suspend);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Unsuspend);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> TerminateServerAsync(PanelTerminateContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Terminate);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePlanAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.ChangePlan);
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestServerConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Test);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StartServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Start);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StopServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Stop);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> RebootServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Reboot);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildServerAsync(VirtualServerRebuildContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Rebuild);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.ResetPassword);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> CreateConsoleSessionAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Console);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> GetServerUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Usage);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(VirtualServerCatalogContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Images);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(VirtualServerCatalogContext context, CancellationToken ct)
    {
        var script = FakeVirtualServerScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Plans);
    }
}
