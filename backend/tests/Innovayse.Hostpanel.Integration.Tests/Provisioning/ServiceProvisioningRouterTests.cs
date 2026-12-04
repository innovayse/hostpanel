using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <see cref="Innovayse.Hostpanel.Application.Provisioning.Common.ServiceProvisioningRouter"/>: the one decision between a hosting
/// panel and a virtual server platform, made from the capability of the plugin that serves the server's module. A virtual server
/// module sends every lifecycle call to the gateway, a panel module keeps the panel provider, a module both kinds serve stays with the
/// panel, and the modules of activated virtual server plugins count as supported modules.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ServiceProvisioningRouterTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A create on a virtual server module reaches the plugin's create with the order's domain as the name, its package as the plan and its password as the root password.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_VirtualServerModule_CreatesTheServerAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var result = await harness.Router().ProvisionAsync(harness.Connection, Order(), null, null, CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Created);
        result.ProvisioningRef.Should().Be("vm-1");
        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerCreateContext>().Which;
        context.Name.Should().Be("vps1.example.com");
        context.Plan.Name.Should().Be("Small");
        context.RootPassword.Should().Be("pw-secret-1");
        context.ImageId.Should().Be(VirtualServerProvisionOrder.NoImage);
        context.Client.ClientReference.Should().Be(harness.ClientReference(3));
        harness.Script.Received.Should().BeEmpty();
    }

    /// <summary>The image the product names is the image the plugin is asked to create the server from, and a product that names none sends the no-image marker.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_VirtualServerModule_CreatesTheServerFromTheProductsImageAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var router = harness.Router();

        await router.ProvisionAsync(harness.Connection, Order(), "img-debian", null, CancellationToken.None);
        await router.ProvisionAsync(harness.Connection, Order(), null, null, CancellationToken.None);

        harness.VirtualServerScript.Received.OfType<VirtualServerCreateContext>().Select(c => c.ImageId)
            .Should().Equal("img-debian", VirtualServerProvisionOrder.NoImage);
    }

    /// <summary>The location the service resolved is the location the plugin is asked to create the server in; none leaves it unset.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_VirtualServerModule_CreatesTheServerInTheServicesLocationAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var router = harness.Router();

        await router.ProvisionAsync(harness.Connection, Order(), null, "loc-fra", CancellationToken.None);
        await router.ProvisionAsync(harness.Connection, Order(), null, null, CancellationToken.None);

        harness.VirtualServerScript.Received.OfType<VirtualServerCreateContext>().Select(c => c.LocationId)
            .Should().Equal("loc-fra", null);
    }

    /// <summary>Suspend, unsuspend, terminate and change package on a virtual server module each reach the plugin's own operation.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Lifecycle_VirtualServerModule_ReachesTheVirtualServerOperationsAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var router = harness.Router();

        await router.SuspendAsync(harness.Connection, new SuspendAccountOrder(7, "vm-7", "Overdue"), CancellationToken.None);
        await router.UnsuspendAsync(harness.Connection, new UnsuspendAccountOrder(7, "vm-7"), CancellationToken.None);
        await router.ChangePackageAsync(harness.Connection, new ChangeAccountPackageOrder(7, "vm-7", "Large"), CancellationToken.None);
        await router.TerminateAsync(harness.Connection, new TerminateAccountOrder(7, "vm-7", "Cancelled"), CancellationToken.None);

        var received = harness.VirtualServerScript.Received.ToList();
        received.Should().HaveCount(4);
        received[0].Should().BeOfType<PanelSuspendContext>().Which.Service.Should().Be(new PanelService(7, "vm-7"));
        received[1].Should().BeOfType<PanelAccountContext>();
        received[2].Should().BeOfType<PanelChangePackageContext>().Which.Package.Name.Should().Be("Large");
        received[3].Should().BeOfType<PanelTerminateContext>().Which.Reason.Should().Be("Cancelled");
        harness.Script.Received.Should().BeEmpty();
    }

    /// <summary>A refusal on a virtual server module reaches the caller as the platform's code, as the panel path does.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Lifecycle_VirtualServerModule_PassesTheRefusalCodeOnAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Suspend = PanelActionResult.NotSupported();

        var act = () => harness.Router().SuspendAsync(harness.Connection, new SuspendAccountOrder(7, "vm-7", null), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }

    /// <summary>Every lifecycle call on a hosting panel module keeps the panel provider, and the virtual server plugin is never called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Lifecycle_PanelModule_KeepsThePanelProviderAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));
        var router = harness.Router();

        await router.ProvisionAsync(harness.Connection, Order(), null, null, CancellationToken.None);
        await router.SuspendAsync(harness.Connection, new SuspendAccountOrder(7, "acct-7", "Overdue"), CancellationToken.None);
        await router.UnsuspendAsync(harness.Connection, new UnsuspendAccountOrder(7, "acct-7"), CancellationToken.None);
        await router.ChangePackageAsync(harness.Connection, new ChangeAccountPackageOrder(7, "acct-7", "Pro"), CancellationToken.None);
        await router.TerminateAsync(harness.Connection, new TerminateAccountOrder(7, "acct-7", "Cancelled"), CancellationToken.None);

        harness.Script.Received.Should().HaveCount(5);
        harness.Script.Received.First().Should().BeOfType<PanelCreateAccountContext>();
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>A module both a panel plugin and a virtual server plugin serve stays with the panel, so a working module is never taken over.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_ModuleBothKindsServe_StaysWithThePanelAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));
        var both = Resolver(
            PanelPluginHarness.Plugin(harness.PluginId, typeof(FakePanelPlugin), [harness.Module], [PluginCapabilities.ProvisioningPanel]),
            PanelPluginHarness.Plugin("cloud", typeof(FakeVirtualServerPlugin), [harness.Module], [PluginCapabilities.VirtualServer]));

        await harness.Router(both).SuspendAsync(harness.Connection, new SuspendAccountOrder(7, "acct-7", null), CancellationToken.None);

        harness.Script.Received.Should().ContainSingle();
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>Two virtual server plugins serving the module refuse the call with <c>PANEL_PLUGIN_CONFLICT</c>, never picking one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_TwoVirtualServerPluginsServingTheModule_IsAConflictAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var doubled = Resolver(
            PanelPluginHarness.Plugin("first", typeof(FakeVirtualServerPlugin), [harness.Module], [PluginCapabilities.VirtualServer]),
            PanelPluginHarness.Plugin("second", typeof(FakeVirtualServerPlugin), [harness.Module], [PluginCapabilities.VirtualServer]));

        var act = () => harness.Router(doubled).ProvisionAsync(harness.Connection, Order(), null, null, CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>A virtual server plugin that is switched off answers unavailable and is not silently replaced by another provider.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_SwitchedOffVirtualServerPlugin_IsUnavailableAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), enabled: false);

        var act = () => harness.Router().ProvisionAsync(harness.Connection, Order(), null, null, CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
    }

    /// <summary>The modules of an activated virtual server plugin are supported, and the plain Linux module still is not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SupportedModules_IncludeAnActivatedVirtualServerPluginsModulesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var supported = await harness.Router().SupportedModulesAsync(CancellationToken.None);

        supported.Should().Contain(harness.Module).And.NotContain(ServerModules.Linux);
    }

    /// <summary>A virtual server plugin that is switched off contributes no module.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SupportedModules_ExcludeASwitchedOffVirtualServerPluginAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), enabled: false);

        var supported = await harness.Router().SupportedModulesAsync(CancellationToken.None);

        supported.Should().BeEmpty();
    }

    /// <summary>Builds the order every create test sends: a service whose domain, package and password a virtual server uses as name, plan and root password.</summary>
    /// <returns>The order.</returns>
    private static ProvisionAccountOrder Order()
    {
        return new ProvisionAccountOrder(7, "vps1.example.com", "alice", "pw-secret-1", "Small", 3, "owner@example.test", "Olga Owner");
    }

    /// <summary>Builds a resolver over a registry of the given plugins.</summary>
    /// <param name="plugins">The loaded plugins.</param>
    /// <returns>The resolver.</returns>
    private static ServerModulePluginResolver Resolver(params LoadedPlugin[] plugins)
    {
        return new ServerModulePluginResolver(PluginActivationTestSeeds.Registry(plugins), NullLogger<ServerModulePluginResolver>.Instance);
    }
}
