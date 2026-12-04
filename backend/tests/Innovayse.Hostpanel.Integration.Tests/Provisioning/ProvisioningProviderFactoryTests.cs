using System.Security.Cryptography;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Provisioning;
using Innovayse.Hostpanel.Infrastructure.Provisioning.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// Tests for <see cref="ProvisioningProviderFactory"/> with no panel plugin installed: the host provisions no panel itself, so
/// every module is an unavailable panel, and the development switch answers with its in-process stand-in.
/// </summary>
public sealed class ProvisioningProviderFactoryTests
{
    /// <summary>Builds the server row a provider is created for.</summary>
    /// <param name="module">The server's control panel module.</param>
    /// <returns>The server connection.</returns>
    private static ServerConnectionDto ServerRow(string module = TestPanelModules.Primary) =>
        new(1, "srv", module, "panel.example.test", null, "hash", "root", "panel-token");

    /// <summary>Builds the factory under test with the given options.</summary>
    /// <param name="options">The provisioning options.</param>
    /// <returns>The factory.</returns>
    private static ProvisioningProviderFactory BuildFactory(ProvisioningOptions options)
    {
        // No plugin is installed; the connection reader is never reached.
        var plugins = DetachedPanelPlugins.Build();
        return new ProvisioningProviderFactory(
            NullLoggerFactory.Instance,
            Options.Create(options),
            plugins.Resolver,
            plugins.Registry,
            plugins.Activator,
            plugins.Caller,
            null!,
            new PluginReferences(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
    }

    /// <summary>A module no installed plugin serves is answered as an unavailable panel, the code a plugin that is off answers.</summary>
    /// <param name="module">The server's module.</param>
    [Theory]
    [InlineData(TestPanelModules.Primary)]
    [InlineData(TestPanelModules.Second)]
    [InlineData(ServerModules.Linux)]
    [InlineData(ServerModules.Sandbox)]
    public void CreateFor_Throws_ForAModuleNoPluginServes(string module)
    {
        var factory = BuildFactory(new ProvisioningOptions());

        var act = () => factory.CreateFor(ServerRow(module));

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
    }

    /// <summary>With no plugin installed the host supports no module: it provisions no panel itself.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SupportedModules_WithNoPlugin_IsEmptyAsync()
    {
        var factory = BuildFactory(new ProvisioningOptions());

        (await factory.SupportedModulesAsync(CancellationToken.None)).Should().BeEmpty();
    }

    /// <summary>The development switch supports the sandbox stand-in the seeded servers carry, and builds a provider for it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SupportedModules_WithTheFakeProvider_IsTheSandboxAsync()
    {
        var factory = BuildFactory(new ProvisioningOptions { UseFakeProvider = true });

        (await factory.SupportedModulesAsync(CancellationToken.None)).Should().Equal(ServerModules.Sandbox);
        factory.CreateFor(ServerRow(ServerModules.Sandbox)).Should().BeOfType<DevelopmentProvisioningProvider>();
    }

    /// <summary>The server row prints without its API token, so a log line of it leaks nothing.</summary>
    [Fact]
    public void ServerConnection_ToString_HidesTheApiToken()
    {
        var server = new ServerConnectionDto(1, "srv", TestPanelModules.Primary, "panel.example.test", null, null, "root", "panel-secret-token");

        server.ToString().Should().NotContain("panel-secret-token").And.Contain("root");
    }

    /// <summary>The development switch returns the in-process provider for any server and never builds a panel client.</summary>
    [Fact]
    public void CreateFor_ReturnsTheDevelopmentProvider_WhenTheFakeProviderIsOn()
    {
        var factory = BuildFactory(new ProvisioningOptions { UseFakeProvider = true });

        var provider = factory.CreateFor(ServerRow());

        provider.Should().BeOfType<DevelopmentProvisioningProvider>();
    }
}
