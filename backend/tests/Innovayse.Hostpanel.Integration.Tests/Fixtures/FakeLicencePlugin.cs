using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>A licence provider plugin that answers what its <see cref="FakeLicenceScript"/> says and records every context it receives.</summary>
public class FakeLicencePlugin : ILicenceProviderPlugin
{
    /// <summary>Initializes a new instance of the <see cref="FakeLicencePlugin"/> class.</summary>
    /// <param name="configuration">The plugin's configuration, which the real activator supplies.</param>
    /// <param name="transport">The transport the plugin sends its requests on, which the real activator supplies.</param>
    public FakeLicencePlugin(IConfiguration configuration, IPanelTransport transport)
    {
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>> ListLicenceProductsAsync(LicenceCatalogContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Products);
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> IssueLicenceAsync(LicenceIssueContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Issue);
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> GetLicenceAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Get);
    }

    /// <inheritdoc/>
    public Task<ValueResult<LicenceDetails, PanelRefusalReason>> RebindLicenceAsync(LicenceRebindContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Rebind);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendLicenceAsync(PanelSuspendContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Suspend);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendLicenceAsync(PanelAccountContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Unsuspend);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> CancelLicenceAsync(PanelTerminateContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Cancel);
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestLicenceConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var script = FakeLicenceScript.For(context.Server);
        script.Note(context);
        return Task.FromResult(script.Test);
    }
}
