using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary><see cref="PluginOfferGate"/> against Postgres: which plugins may sell an offer now.</summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PluginOfferGateTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A switched on, configured plugin that takes fulfilment sells.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task IsSelling_AFulfillingPluginThatIsOn_IsTrue()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = PluginActivationTestSeeds.NewId("gate-on");
        var gate = Gate(db, Fulfilling(id));
        await PluginActivationTestSeeds.EnableAsync(db, id);

        (await gate.IsSellingAsync(id, CancellationToken.None)).Should().BeTrue();
        gate.IsInstalled(id).Should().BeTrue();
        gate.NeverFulfils(id).Should().BeFalse();
    }

    /// <summary>A disabled plugin, and one missing a required setting, sell nothing but are installed.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task IsSelling_DisabledOrUnconfigured_IsFalse()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var disabled = PluginActivationTestSeeds.NewId("gate-off");
        var unconfigured = PluginActivationTestSeeds.NewId("gate-bare");
        var gate = Gate(db, Fulfilling(disabled), Fulfilling(unconfigured, requiresApiKey: true));
        await PluginActivationTestSeeds.EnableAsync(db, unconfigured);

        (await gate.IsSellingAsync(disabled, CancellationToken.None)).Should().BeFalse();
        (await gate.IsSellingAsync(unconfigured, CancellationToken.None)).Should().BeFalse();
        gate.IsInstalled(disabled).Should().BeTrue();
        gate.IsInstalled(unconfigured).Should().BeTrue();
    }

    /// <summary>A plugin waiting for its data migration sells nothing.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task IsSelling_MigrationPending_IsFalse()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = PluginActivationTestSeeds.NewId("gate-migrating");
        var registry = PluginActivationTestSeeds.Registry(Fulfilling(id));
        registry.MarkMigrationPending(id);
        var gate = new PluginOfferGate(PluginActivationTestSeeds.Activator(factory, db, registry: registry), registry);
        await PluginActivationTestSeeds.EnableAsync(db, id);

        (await gate.IsSellingAsync(id, CancellationToken.None)).Should().BeFalse();
    }

    /// <summary>A plugin that takes no fulfilment sells nothing, and one that is not loaded is neither installed nor selling.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task IsSelling_WithoutFulfilmentOrNotLoaded_IsFalse()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = PluginActivationTestSeeds.NewId("gate-mute");
        var gate = Gate(db, PluginActivationTestSeeds.Plugin(
            id, PluginType.App, typeof(EchoAppPlugin), capabilities: [PluginCapabilities.Endpoints]));
        await PluginActivationTestSeeds.EnableAsync(db, id);

        (await gate.IsSellingAsync(id, CancellationToken.None)).Should().BeFalse();
        gate.NeverFulfils(id).Should().BeTrue();
        (await gate.IsSellingAsync("gone", CancellationToken.None)).Should().BeFalse();
        gate.IsInstalled("gone").Should().BeFalse();
    }

    /// <summary>Builds a fulfilment plugin.</summary>
    /// <param name="id">The plugin id.</param>
    /// <param name="requiresApiKey">Whether it has a required setting.</param>
    /// <returns>The loaded plugin.</returns>
    private static LoadedPlugin Fulfilling(string id, bool requiresApiKey = false) =>
        PluginActivationTestSeeds.Plugin(id, PluginType.Fulfilment, typeof(ConfigurationCapturingFulfilmentPlugin), requiresApiKey);

    /// <summary>Builds the gate over a registry holding the plugins.</summary>
    /// <param name="db">The context settings are read from.</param>
    /// <param name="plugins">The loaded plugins.</param>
    /// <returns>The gate.</returns>
    private PluginOfferGate Gate(AppDbContext db, params LoadedPlugin[] plugins)
    {
        var registry = PluginActivationTestSeeds.Registry(plugins);
        return new PluginOfferGate(PluginActivationTestSeeds.Activator(factory, db, registry: registry), registry);
    }
}
