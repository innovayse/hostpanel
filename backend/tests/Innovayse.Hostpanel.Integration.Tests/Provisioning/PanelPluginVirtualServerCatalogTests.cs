using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// The reads an admin sets a product up from and reconciles a platform with: the plans, and the servers the platform holds. Run
/// through the real gateway against a fake plugin built by the activator, so what the plugin answers (a list, an empty list, not
/// supported, a refusal, a listing page by page) and what the plugin declares are mapped onto the port the admin handlers use.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PanelPluginVirtualServerCatalogTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The plans the plugin lists reach the admin with their sizes, and the plugin receives the stored server.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Plans_AreListedForTheStoredServerAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var plans = await harness.Gateway().ListPlansAsync(CancellationToken.None);

        plans.Select(p => (p.Name, p.CpuCores, p.MemoryBytes, p.DiskBytes)).Should().Equal(
            ("Small", 1, 1024L * 1024 * 1024, 20L * 1024 * 1024 * 1024), ("Large", null, null, null));
        harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerCatalogContext>()
            .Which.Server.ServerId.Should().Be(harness.Server.Id);
    }

    /// <summary>A plan's display name reaches the admin beside its name, which stays the value a product stores; a plan without one has none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Plans_CarryTheirDisplayNameBesideTheNameAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Plans = ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done(
            [new VirtualServerPlan("plan-17", 2, null, null) { DisplayName = "Small" }, new VirtualServerPlan("plan-18", null, null, null)]);

        var plans = await harness.Gateway().ListPlansAsync(CancellationToken.None);

        plans.Select(p => (p.Name, p.DisplayName)).Should().Equal(("plan-17", "Small"), ("plan-18", null));
    }

    /// <summary>A platform with no plan is an empty list, not a refusal.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Plans_NoneListed_IsAnEmptyListAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Plans = ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done([]);

        var plans = await harness.Gateway().ListPlansAsync(CancellationToken.None);

        plans.Should().BeEmpty();
    }

    /// <summary>A platform that cannot list plans is refused with the not supported code, so the screen asks for the plan by hand.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Plans_NotSupported_IsRefusedWithItsCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Plans = ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.NotSupported();

        var act = () => harness.Gateway().ListPlansAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }

    /// <summary>The locations the plugin lists reach the admin with their country, city and plans.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Locations_AreListedForTheStoredServerAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerLocationPlugin));

        var locations = await harness.Gateway().ListLocationsAsync(CancellationToken.None);

        locations.Select(l => (l.Id, l.Name, l.CountryCode, l.City)).Should().Equal(
            ("eu-1", "Frankfurt, DE", "DE", "Frankfurt"), ("us-1", "Newark, US", null, null));
        locations[0].AvailablePlans.Should().Equal("Small");
        locations[1].AvailablePlans.Should().BeNull();
        harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerCatalogContext>()
            .Which.Server.ServerId.Should().Be(harness.Server.Id);
    }

    /// <summary>A plugin that does not declare the location catalogue is never asked for it: the answer is the not supported code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Locations_PluginDoesNotDeclareTheCatalogue_IsNotSupportedAndNotAskedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var act = () => harness.Gateway().ListLocationsAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>A refusal of the location catalogue carries the platform's own code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Locations_PluginRefuses_CarriesItsCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerLocationPlugin));
        harness.VirtualServerScript.Locations =
            ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);

        var act = () => harness.Gateway().ListLocationsAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ACCESS_DENIED);
    }

    /// <summary>A plugin that does not declare the listing is never asked for it: the answer is the not supported code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Servers_PluginDoesNotDeclareTheListing_IsNotSupportedAndNotAskedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var act = () => harness.Gateway().ListServersAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>A plugin that declares the listing and answers not supported is refused with the same code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Servers_PluginAnswersNotSupported_IsRefusedWithItsCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerListPlugin));
        harness.VirtualServerScript.ServerPages = [PanelAccountListResult.NotSupported()];

        var act = () => harness.Gateway().ListServersAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }

    /// <summary>A refusal of the listing carries the platform's own code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Servers_PluginRefuses_CarriesItsCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerListPlugin));
        harness.VirtualServerScript.ServerPages = [PanelAccountListResult.Refused(PanelRefusalReason.AccessDenied)];

        var act = () => harness.Gateway().ListServersAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ACCESS_DENIED);
    }

    /// <summary>The listing is followed page by page to its end, each server is mapped once, and the cursor of one page is the one the next call sends.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Servers_AreFollowedAcrossPagesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerListPlugin));
        harness.VirtualServerScript.ServerPages =
        [
            PanelAccountListResult.Page([new PanelAccount("vm-1", "web-1", PanelAccountStatus.Active, "Small", null)], "1"),
            PanelAccountListResult.Page([new PanelAccount("vm-2", null, PanelAccountStatus.Suspended, null, null)], null),
        ];

        var servers = await harness.Gateway().ListServersAsync(CancellationToken.None);

        servers.Select(s => (s.ProvisioningRef, s.Name, s.Status, s.Plan)).Should().Equal(
            ("vm-1", "web-1", HostedAccountStatus.Active, "Small"), ("vm-2", null, HostedAccountStatus.Suspended, null));
        harness.VirtualServerScript.Received.OfType<PanelListAccountsContext>().Select(c => c.Cursor).Should().Equal(null, "1");
    }

    /// <summary>A platform that never stops answering a next page is cut off at the page limit with a refusal, not listed forever.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Servers_ListingThatNeverEnds_IsRefusedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerListPlugin));
        harness.VirtualServerScript.ServerPages = [PanelAccountListResult.Page([], "0")];

        var act = () => harness.Gateway().ListServersAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_REFUSED);
    }
}
