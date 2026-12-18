using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>
/// <c>PluginHostingService.EnsureWebsiteAsync</c> and the shared zones of <c>hosting.shared_zones</c>: a companion name of the
/// service's domain under a shared zone is accepted, refused when no zone is set, and refused when another service that is
/// not terminated owns that name.
/// </summary>
/// <param name="fixture">The host with the hosting plugins.</param>
public sealed class PluginHostingSharedZoneTests(PluginHostAccessFixture fixture) : IClassFixture<PluginHostAccessFixture>
{
    /// <summary>The shared zone the tests configure.</summary>
    private const string Zone = "sites.example.net";

    /// <summary>With the zone set, the companion name of the service's domain is set up.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompanionUnderSharedZone_IsAcceptedAsync()
    {
        var owner = await fixture.OwnerWithDomainBoundToAsync("zone-ok", fixture.HostingPluginId);
        // The domain is one label under the zone, the only depth that has a companion.
        await fixture.SetDomainAsync(owner.ServiceId, "zoneok." + Zone);
        await SetZonesAsync(Zone);
        try
        {
            var website = await EnsureAsync(owner, "zoneok-stage." + Zone);
            website.Hostname.Should().Be("zoneok-stage." + Zone);
        }
        finally
        {
            await SetZonesAsync(string.Empty);
        }
    }

    /// <summary>With no zone set, the same companion name is refused as an invalid request.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompanionWithoutSharedZone_IsRefusedAsync()
    {
        var owner = await fixture.OwnerWithDomainBoundToAsync("zone-none", fixture.HostingPluginId);
        await fixture.SetDomainAsync(owner.ServiceId, "shop." + Zone);
        await SetZonesAsync(string.Empty);

        var failure = await RefusalAsync(owner, "shop-stage." + Zone);

        failure.Should().Be(PluginHostAccessFailure.InvalidRequest);
        fixture.HostingAgents().AgentFor(owner.ServerId).Calls.Should().BeEmpty();
    }

    /// <summary>A companion name that is the domain of another service that is not terminated is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompanionOwnedByAnotherActiveService_IsRefusedAsync()
    {
        var owner = await fixture.OwnerWithDomainBoundToAsync("zone-taken", fixture.HostingPluginId);
        var other = await fixture.OwnerWithDomainAsync("zone-taken-other");
        await fixture.SetDomainAsync(owner.ServiceId, "shop." + Zone);
        await fixture.SetDomainAsync(other.ServiceId, "shop-stage." + Zone);
        await SetZonesAsync(Zone);
        try
        {
            var failure = await RefusalAsync(owner, "shop-stage." + Zone);

            failure.Should().Be(PluginHostAccessFailure.InvalidRequest);
            fixture.HostingAgents().AgentFor(owner.ServerId).Calls.Should().BeEmpty();
        }
        finally
        {
            await SetZonesAsync(string.Empty);
        }
    }

    /// <summary>Stores the value of the shared zones setting, creating the row when it does not exist.</summary>
    /// <param name="value">The zones, one per line; empty for none.</param>
    /// <returns>A task that completes once the row is saved.</returns>
    private async Task SetZonesAsync(string value)
    {
        using var scope = fixture.Host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == HostingSettingKeys.SharedZones);
        if (row is null)
        {
            db.Settings.Add(Setting.Create(HostingSettingKeys.SharedZones, value, null));
        }
        else
        {
            row.UpdateValue(value);
        }

        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Sets a website up as the hosting plugin does and returns the answer.</summary>
    /// <param name="owner">The service's owner scenario.</param>
    /// <param name="hostname">The host name.</param>
    /// <returns>The website.</returns>
    private Task<PluginWebsite> EnsureAsync(SshOwnerScenario owner, string hostname)
    {
        return fixture.AsHostingPluginAsync(
            PluginHostAccessFixture.ClientCall(fixture.HostingPluginId, owner.ClientId),
            api => api.EnsureWebsiteAsync(owner.ServiceId, new PluginWebsiteSpec(hostname, "sites/app", "8.3", true), CancellationToken.None));
    }

    /// <summary>Sets a website up and returns the refusal the plugin catches.</summary>
    /// <param name="owner">The service's owner scenario.</param>
    /// <param name="hostname">The host name.</param>
    /// <returns>The failure the host reported.</returns>
    private async Task<PluginHostAccessFailure> RefusalAsync(SshOwnerScenario owner, string hostname)
    {
        return await fixture.AsHostingPluginAsync(
            PluginHostAccessFixture.ClientCall(fixture.HostingPluginId, owner.ClientId),
            async api =>
            {
                var act = () => api.EnsureWebsiteAsync(
                    owner.ServiceId, new PluginWebsiteSpec(hostname, "sites/app", "8.3", true), CancellationToken.None);
                return (await act.Should().ThrowAsync<PluginHostAccessException>()).Which.Failure;
            });
    }
}
