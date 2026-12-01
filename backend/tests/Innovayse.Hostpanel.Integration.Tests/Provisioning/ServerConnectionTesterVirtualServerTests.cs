using System.Security.Authentication;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Provisioning;
using Innovayse.Hostpanel.Infrastructure.Provisioning.Settings;
using Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <see cref="ServerConnectionTester"/> for a server whose module a virtual server plugin serves: the plugin's connection test runs with
/// the stored server (password included), each answer becomes the result the admin screen reads, and a plugin that is off, throwing or
/// doubled never throws out of the tester.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ServerConnectionTesterVirtualServerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A connected plugin answers a successful result with the version and server count the plugin reported.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task TestAsync_Connected_CarriesTheVersionAndTheCountAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Test = PanelConnectionTestResult.Connected("2.4.6", 17);

        var result = await Tester(harness).TestAsync(harness.Server, CancellationToken.None);

        result.Connected.Should().BeTrue();
        result.AccountsCount.Should().Be(17);
        result.Version.Should().Be("2.4.6");
        result.ErrorCode.Should().BeNull();
    }

    /// <summary>The plugin receives the stored server, with its password.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task TestAsync_HandsThePluginTheStoredServerAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        await Tester(harness).TestAsync(harness.Server, CancellationToken.None);

        var server = harness.VirtualServerScript.Received.Single().Should().BeOfType<PanelTestConnectionContext>().Which.Server;
        server.ServerId.Should().Be(harness.Server.Id);
        server.Password.Should().Be(PanelPluginHarness.ServerPassword);
    }

    /// <summary>Each way the connection can fail is its own code, never a thrown exception.</summary>
    /// <param name="outcome">What the plugin reports.</param>
    /// <param name="code">The code the result carries.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelConnectionOutcome.NotConfigured, HostpanelErrorCodes.SERVER_CONNECTION_NOT_CONFIGURED)]
    [InlineData(PanelConnectionOutcome.AuthenticationFailed, HostpanelErrorCodes.SERVER_CONNECTION_AUTH_FAILED)]
    [InlineData(PanelConnectionOutcome.Unreachable, HostpanelErrorCodes.SERVER_CONNECTION_UNREACHABLE)]
    public async Task TestAsync_Failed_CarriesItsCodeAsync(PanelConnectionOutcome outcome, string code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Test = PanelConnectionTestResult.Failed(outcome);

        var result = await Tester(harness).TestAsync(harness.Server, CancellationToken.None);

        result.Connected.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
    }

    /// <summary>A plugin that is switched off fails the test with <c>PANEL_PLUGIN_UNAVAILABLE</c>.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task TestAsync_SwitchedOffPlugin_IsUnavailableAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), enabled: false);

        var result = await Tester(harness).TestAsync(harness.Server, CancellationToken.None);

        result.Connected.Should().BeFalse();
        result.ErrorCode.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
    }

    /// <summary>A plugin that throws fails the test by the kind of failure, and nothing it said reaches the result.</summary>
    /// <param name="kind">The kind of exception: <c>plain</c>, <c>timeout</c> or <c>tls</c>.</param>
    /// <param name="code">The code the result carries.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("plain", HostpanelErrorCodes.SERVER_CONNECTION_UNREACHABLE)]
    [InlineData("timeout", HostpanelErrorCodes.SERVER_CONNECTION_TIMED_OUT)]
    [InlineData("tls", HostpanelErrorCodes.SERVER_CONNECTION_TLS_FAILED)]
    public async Task TestAsync_ThrowingPlugin_IsClassifiedByKindAsync(string kind, string code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Throw = kind switch
        {
            "timeout" => new TimeoutException("secret platform text"),
            "tls" => new HttpRequestException("secret", new AuthenticationException("secret handshake")),
            _ => new InvalidOperationException("secret platform text"),
        };

        var result = await Tester(harness).TestAsync(harness.Server, CancellationToken.None);

        result.Connected.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.Version.Should().BeNull();
    }

    /// <summary>Two installed plugins declaring the module fail the test with <c>PANEL_PLUGIN_CONFLICT</c>, and neither is called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task TestAsync_TwoPluginsServingTheModule_IsAConflictAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var registry = PluginActivationTestSeeds.Registry(
            PanelPluginHarness.Plugin("first", typeof(FakeVirtualServerPlugin), [harness.Module], [PluginCapabilities.VirtualServer]),
            PanelPluginHarness.Plugin("second", typeof(FakeVirtualServerPlugin), [harness.Module.ToUpperInvariant()], [PluginCapabilities.VirtualServer]));
        var tester = Tester(harness, new ServerModulePluginResolver(registry, NullLogger<ServerModulePluginResolver>.Instance));

        var result = await tester.TestAsync(harness.Server, CancellationToken.None);

        result.Connected.Should().BeFalse();
        result.ErrorCode.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_CONFLICT);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>A hosting panel plugin that serves the module wins: the panel contract is tested, the virtual server one is not called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task TestAsync_PanelPluginServingTheSameModule_WinsAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));
        var registry = PluginActivationTestSeeds.Registry(
            PanelPluginHarness.Plugin(harness.PluginId, typeof(FakePanelPlugin), [harness.Module], [PluginCapabilities.ProvisioningPanel]),
            PanelPluginHarness.Plugin("cloud", typeof(FakeVirtualServerPlugin), [harness.Module], [PluginCapabilities.VirtualServer]));
        var tester = Tester(harness, new ServerModulePluginResolver(registry, NullLogger<ServerModulePluginResolver>.Instance));

        var result = await tester.TestAsync(harness.Server, CancellationToken.None);

        result.Connected.Should().BeTrue();
        harness.Script.Received.Should().ContainSingle();
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>Builds the tester over the harness's real registry, activator and caller.</summary>
    /// <param name="harness">The installed plugin.</param>
    /// <param name="resolver">The resolver to use instead of the harness's own, or null.</param>
    /// <returns>The tester.</returns>
    private static ServerConnectionTester Tester(PanelPluginHarness harness, ServerModulePluginResolver? resolver = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClient();
        var provider = services.BuildServiceProvider();
        return new ServerConnectionTester(
            provider.GetRequiredService<IHttpClientFactory>(),
            provider.GetRequiredService<ILoggerFactory>(),
            Options.Create(new ProvisioningOptions()),
            NullLogger<ServerConnectionTester>.Instance,
            resolver ?? harness.Resolver,
            harness.Caller);
    }
}
