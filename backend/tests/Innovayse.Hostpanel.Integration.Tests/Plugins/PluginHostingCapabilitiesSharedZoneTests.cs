using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Plugins;

/// <summary>
/// <see cref="IPluginHostHostingApi.GetHostingCapabilitiesAsync"/> reports the operator's shared zones of
/// <c>hosting.shared_zones</c>, and none when the setting is empty.
/// </summary>
/// <param name="fixture">The host with the hosting plugins.</param>
public sealed class PluginHostingCapabilitiesSharedZoneTests(PluginHostAccessFixture fixture) : IClassFixture<PluginHostAccessFixture>
{
    /// <summary>The zones set in the setting, one per line, are reported as parsed.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConfiguredZones_AreReportedAsync()
    {
        var owner = await fixture.OwnerWithDomainBoundToAsync("caps-zones", fixture.HostingPluginId);
        await SetZonesAsync("Sites.Example.Net\nother.example.org");
        try
        {
            var caps = await CapabilitiesAsync(owner);

            caps.SharedZones.Should().Equal("sites.example.net", "other.example.org");
        }
        finally
        {
            await SetZonesAsync(string.Empty);
        }
    }

    /// <summary>With the setting empty, no zone is reported.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnsetZones_AreReportedEmptyAsync()
    {
        var owner = await fixture.OwnerWithDomainBoundToAsync("caps-nozones", fixture.HostingPluginId);
        await SetZonesAsync(string.Empty);

        var caps = await CapabilitiesAsync(owner);

        caps.SharedZones.Should().BeEmpty();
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

    /// <summary>Reads the capabilities as the hosting plugin does.</summary>
    /// <param name="owner">The service's owner scenario.</param>
    /// <returns>The capabilities.</returns>
    private Task<PluginHostingCapabilities> CapabilitiesAsync(SshOwnerScenario owner)
    {
        return fixture.AsHostingPluginAsync(
            PluginHostAccessFixture.ClientCall(fixture.HostingPluginId, owner.ClientId),
            api => api.GetHostingCapabilitiesAsync(owner.ServiceId, CancellationToken.None));
    }
}
