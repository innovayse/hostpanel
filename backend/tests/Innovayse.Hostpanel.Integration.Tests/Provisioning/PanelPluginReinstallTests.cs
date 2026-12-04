using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Infrastructure.Plugins;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// The reinstall and the product options of <see cref="Infrastructure.Provisioning.PanelPluginProvisioningProvider"/>: a reinstall
/// reaches only a plugin that declares <c>provisioningPanelReinstall</c>, its answer maps onto the port like every account action,
/// and the product options of a create reach the plugin unchanged.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PanelPluginReinstallTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A plugin that declares the reinstall receives the service and its account reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reinstall_DeclaredPlugin_ReceivesTheAccountAsync()
    {
        using var harness = await Reinstalling();

        await harness.Provider().ReinstallAsync(new ReinstallAccountOrder(7, "acct-7"), CancellationToken.None);

        var context = harness.Script.Received.Single().Should().BeOfType<PanelAccountContext>().Which;
        context.Service.ServiceId.Should().Be(7);
        context.Service.ProvisioningRef.Should().Be("acct-7");
    }

    /// <summary>A reinstall the panel accepted and still runs is a success: a repeat does not start a second one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reinstall_Pending_IsASuccessAsync()
    {
        using var harness = await Reinstalling();
        harness.Script.Action = PanelActionResult.Pending();

        var act = () => harness.Provider().ReinstallAsync(new ReinstallAccountOrder(7, "acct-7"), CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    /// <summary>A refusal and a missing account are refusals with the panel's code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reinstall_NotFound_IsRefusedWithItsCodeAsync()
    {
        using var harness = await Reinstalling();
        harness.Script.Action = PanelActionResult.NotFound();

        var act = () => harness.Provider().ReinstallAsync(new ReinstallAccountOrder(7, "acct-7"), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND);
    }

    /// <summary>A plugin that does not declare the reinstall is never called and answers not supported.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reinstall_UndeclaredPlugin_IsNotSupportedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));

        var act = () => harness.Provider().ReinstallAsync(new ReinstallAccountOrder(7, "acct-7"), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        harness.Script.Received.Should().BeEmpty();
    }

    /// <summary>A plugin that throws is a call failure whose text never reaches the caller.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reinstall_ThrowingPlugin_IsAFailureWithoutPluginTextAsync()
    {
        using var harness = await Reinstalling();
        harness.Script.Throw = new InvalidOperationException("plugin internal text");

        var act = () => harness.Provider().ReinstallAsync(new ReinstallAccountOrder(7, "acct-7"), CancellationToken.None);

        (await act.Should().ThrowAsync<PanelPluginCallException>()).Which.Message.Should().NotContain("plugin internal text");
    }

    /// <summary>The product options of a create reach the plugin unchanged, and a create without them sends none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_ProductOptions_ReachThePluginAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));
        var options = new Dictionary<string, string> { ["template"] = "5", ["memory"] = "2048" };

        await harness.Provider().ProvisionAsync(Order() with { ProductOptions = options }, CancellationToken.None);
        await harness.Provider().ProvisionAsync(Order(), CancellationToken.None);

        var creates = harness.Script.Received.OfType<PanelCreateAccountContext>().ToList();
        creates[0].ProductOptions.Should().BeEquivalentTo(options);
        creates[1].ProductOptions.Should().BeNull();
    }

    /// <summary>The product options of a package change reach the plugin unchanged, the same as on a create, and a change without them sends none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChangePackage_ProductOptions_ReachThePluginAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));
        var options = new Dictionary<string, string> { ["template"] = "5", ["memory"] = "2048" };

        await harness.Provider().ChangePackageAsync(
            new ChangeAccountPackageOrder(7, "acct-7", "Pro") { ProductOptions = options }, CancellationToken.None);
        await harness.Provider().ChangePackageAsync(new ChangeAccountPackageOrder(7, "acct-7", "Pro"), CancellationToken.None);

        var changes = harness.Script.Received.OfType<PanelChangePackageContext>().ToList();
        changes[0].ProductOptions.Should().BeEquivalentTo(options);
        changes[1].ProductOptions.Should().BeNull();
    }

    /// <summary>Builds a harness whose plugin implements and declares the reinstall.</summary>
    /// <returns>The harness; dispose it when the test ends.</returns>
    private Task<PanelPluginHarness> Reinstalling()
    {
        return PanelPluginHarness.CreateAsync(
            factory, typeof(FakeReinstallPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelReinstall]);
    }

    /// <summary>Builds the order a service is provisioned with: service 7, client 3.</summary>
    /// <returns>The order.</returns>
    private static ProvisionAccountOrder Order()
    {
        return new ProvisionAccountOrder(7, "example.com", "alice", "pw-secret-1", "Basic", 3, "owner@example.test", "Olga Owner");
    }
}
