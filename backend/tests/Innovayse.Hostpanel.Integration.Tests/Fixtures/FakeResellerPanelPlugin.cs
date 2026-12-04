using Hostpanel.Sdk.Plugins.Provisioning;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// <see cref="FakeLoginlessPanelPlugin"/> that also creates reseller accounts, answering the <see cref="FakePanelScript.CreateReseller"/> of
/// the call's server and recording the context.
/// </summary>
public sealed class FakeResellerPanelPlugin : FakeLoginlessPanelPlugin, IProvisioningPanelResellerPlugin
{
    /// <summary>The transport the host injected.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Initializes the plugin the way the activator does.</summary>
    /// <param name="configuration">The plugin's own configuration, which the activator hands every plugin.</param>
    /// <param name="transport">The host's transport, which a real plugin reaches its panel through.</param>
    public FakeResellerPanelPlugin(IConfiguration configuration, IPanelTransport transport)
        : base(configuration, transport)
    {
        _transport = transport;
    }

    /// <inheritdoc/>
    public Task<PanelCreateResult> CreateResellerAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        var script = FakePanelScript.For(context.Server);
        script.Note(context, _transport);
        return Task.FromResult(script.CreateReseller);
    }

    /// <inheritdoc/>
    public Task<PanelAccountListResult> ListResellersAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        var script = FakePanelScript.For(context.Server);
        script.Note(context, _transport);
        return Task.FromResult(script.List(context.Cursor));
    }
}
