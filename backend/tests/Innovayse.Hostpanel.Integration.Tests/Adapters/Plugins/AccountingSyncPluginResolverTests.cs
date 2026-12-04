using Hostpanel.Sdk.Plugins.Accounting;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>
/// <see cref="AccountingSyncPluginResolver.ListActiveIdsAsync"/>: the ids of the enabled, configured accounting sync plugins,
/// found without building any plugin and kept for the rest of the scope, against Postgres.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class AccountingSyncPluginResolverTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>
    /// Only the enabled, fully configured plugins that declare the capability are listed, in id order, and none is built:
    /// the plugin class throws from its constructor.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListActiveIdsAsync_ListsEnabledPluginsWithoutBuildingThem()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = PluginActivationTestSeeds.NewId("a-ledger");
        var second = PluginActivationTestSeeds.NewId("b-ledger");
        var disabled = PluginActivationTestSeeds.NewId("c-ledger");
        var unconfigured = PluginActivationTestSeeds.NewId("d-ledger");
        var undeclared = PluginActivationTestSeeds.NewId("e-ledger");
        string[] accounting = [PluginCapabilities.AccountingSync];
        var registry = PluginActivationTestSeeds.Registry(
            PluginActivationTestSeeds.Plugin(second, PluginType.Fulfilment, typeof(UnbuildableAccountingSyncPlugin), true, accounting),
            PluginActivationTestSeeds.Plugin(first, PluginType.Fulfilment, typeof(UnbuildableAccountingSyncPlugin), capabilities: accounting),
            PluginActivationTestSeeds.Plugin(disabled, PluginType.Fulfilment, typeof(UnbuildableAccountingSyncPlugin), capabilities: accounting),
            PluginActivationTestSeeds.Plugin(unconfigured, PluginType.Fulfilment, typeof(UnbuildableAccountingSyncPlugin), true, accounting),
            PluginActivationTestSeeds.Plugin(undeclared, PluginType.Fulfilment, typeof(UnbuildableAccountingSyncPlugin)));
        await PluginActivationTestSeeds.EnableAsync(db, first, second, unconfigured, undeclared);
        await PluginActivationTestSeeds.StoreAsync(db, second, PluginActivationTestSeeds.ApiKeyField, "k-second");
        var resolver = new AccountingSyncPluginResolver(PluginActivationTestSeeds.Activator(factory, db), registry);

        var ids = await resolver.ListActiveIdsAsync(CancellationToken.None);

        ids.Should().Equal(first, second);
    }

    /// <summary>The answer is kept for the scope: a plugin switched off after the first call is still listed by the same resolver.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListActiveIdsAsync_SecondCall_AnswersFromTheScopeCache()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = PluginActivationTestSeeds.NewId("a-ledger");
        var registry = PluginActivationTestSeeds.Registry(
            PluginActivationTestSeeds.Plugin(
                id, PluginType.Fulfilment, typeof(UnbuildableAccountingSyncPlugin), capabilities: [PluginCapabilities.AccountingSync]));
        await PluginActivationTestSeeds.EnableAsync(db, id);
        var resolver = new AccountingSyncPluginResolver(PluginActivationTestSeeds.Activator(factory, db), registry);
        var firstAnswer = await resolver.ListActiveIdsAsync(CancellationToken.None);

        var enabledKey = IntegrationSettingKeys.EnabledKey(id);
        await db.Settings.Where(s => s.Key == enabledKey).ExecuteDeleteAsync();
        var secondAnswer = await resolver.ListActiveIdsAsync(CancellationToken.None);

        firstAnswer.Should().Equal(id);
        secondAnswer.Should().BeSameAs(firstAnswer);
    }

    /// <summary>An accounting sync plugin that must never be built by the id listing.</summary>
    private sealed class UnbuildableAccountingSyncPlugin : IAccountingSyncPlugin
    {
        /// <summary>Initializes a new instance of the <see cref="UnbuildableAccountingSyncPlugin"/> class; always throws.</summary>
        public UnbuildableAccountingSyncPlugin() =>
            throw new InvalidOperationException("Listing the active ids must not build the plugin.");

        /// <inheritdoc/>
        public Task OnBillingDocumentEventAsync(BillingDocumentEvent billingEvent, CancellationToken ct) => Task.CompletedTask;
    }
}
