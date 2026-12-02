using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Provisioning;
using Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <see cref="VirtualServerGatewayFactory"/> with virtual server plugins installed: a module a plugin serves gets the gateway, two
/// serving plugins refuse, a module nobody serves is unavailable, and a new order may pick only the modules of plugins that are
/// switched on and configured.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class VirtualServerGatewayFactoryTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A server on a module a virtual server plugin serves gets the plugin gateway.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFor_ServedModule_IsThePluginGatewayAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var gateway = harness.GatewayFactory().CreateFor(harness.Connection);

        gateway.Should().BeOfType<PanelPluginVirtualServerGateway>();
    }

    /// <summary>The module is matched ignoring case, so a server saved with another spelling is still served.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFor_ModuleInAnotherCase_IsServedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), serverModule: "cloudhost");
        var stored = new ServerConnectionDto(1, "stored", "CloudHost", "vm.example.test", null, "key");

        var gateway = harness.GatewayFactory().CreateFor(stored);

        gateway.Should().BeOfType<PanelPluginVirtualServerGateway>();
    }

    /// <summary>Two plugins serving a module refuse every call with <c>PANEL_PLUGIN_CONFLICT</c>.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFor_TwoPluginsServingTheModule_RefusesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var doubled = Resolver(
            PanelPluginHarness.Plugin("first", typeof(FakeVirtualServerPlugin), [harness.Module], [PluginCapabilities.VirtualServer]),
            PanelPluginHarness.Plugin("second", typeof(FakeVirtualServerPlugin), [harness.Module], [PluginCapabilities.VirtualServer]));

        var act = () => harness.GatewayFactory(doubled).CreateFor(harness.Connection);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT);
    }

    /// <summary>A module no virtual server plugin serves is unavailable: there is no built in platform to fall back to.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFor_ModuleNobodyServes_IsUnavailableAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var empty = Resolver();

        var act = () => harness.GatewayFactory(empty).CreateFor(harness.Connection);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
    }

    /// <summary>A hosting panel plugin's module is not a virtual server module, so the gateway factory refuses it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFor_PanelPluginModule_IsUnavailableAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));

        var act = () => harness.GatewayFactory().CreateFor(harness.Connection);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
    }

    /// <summary>The modules of a virtual server plugin that is switched on and configured are supported.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SupportedModules_IncludeAnActivatedPluginsModulesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var supported = await harness.GatewayFactory().SupportedModulesAsync(CancellationToken.None);

        supported.Should().ContainSingle().Which.Should().Be(harness.Module);
    }

    /// <summary>A plugin that is switched off contributes no module: an order is never placed on a server its plugin would only refuse.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SupportedModules_ExcludeASwitchedOffPluginsModulesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), enabled: false);

        var supported = await harness.GatewayFactory().SupportedModulesAsync(CancellationToken.None);

        supported.Should().BeEmpty();
    }

    /// <summary>The modules of a hosting panel plugin are not virtual server modules.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SupportedModules_ExcludeAPanelPluginsModulesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));

        var supported = await harness.GatewayFactory().SupportedModulesAsync(CancellationToken.None);

        supported.Should().BeEmpty();
    }

    /// <summary>Builds a resolver over a registry of the given plugins.</summary>
    /// <param name="plugins">The loaded plugins.</param>
    /// <returns>The resolver.</returns>
    private static ServerModulePluginResolver Resolver(params LoadedPlugin[] plugins)
    {
        return new ServerModulePluginResolver(PluginActivationTestSeeds.Registry(plugins), NullLogger<ServerModulePluginResolver>.Instance);
    }
}
