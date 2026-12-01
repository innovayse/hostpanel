using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>POST api/me/services/{id}/server/console</c>: a console is opened only on a platform whose plugin declares the capability,
/// the address and its expiry are answered once with <c>Cache-Control: no-store</c>, and the address never reaches the activity log.
/// The rules an address must meet are the gateway's, covered by <c>PanelPluginVirtualServerClientActionsTests</c>.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class MyServerConsoleTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A console on a platform that declares the capability is opened for the service's reference and answered once, uncached.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Console_IsOpenedAndAnsweredOnceAsync()
    {
        var expiresAt = TestMoments.Present().AddMinutes(5);
        var gateway = new FakeVirtualServerGateway { Console = new VirtualServerConsoleDto("https://console.example.test/session/xyz", expiresAt) };
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "srv-console-ok", FakeVirtualServerModules.WithConsole);

        var response = await owner.Http.PostAsync($"{owner.Route}/console", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue("a console address is a credential and must not be kept by a cache");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("url").GetString().Should().Be("https://console.example.test/session/xyz");
        body.GetProperty("expiresAt").GetDateTimeOffset().Should().Be(expiresAt);
        var reference = await VirtualServerTestSeeds.ReferenceOfAsync(factory, owner.ServiceId);
        gateway.Received.Should().ContainSingle().Which.Should().Be(new VirtualServerOrder(owner.ServiceId, reference));
    }

    /// <summary>A platform whose plugin does not declare the capability is refused without a call to it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PluginWithoutTheConsoleCapability_IsRefusedWithoutACallAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-console-none");

        var response = await owner.Http.PostAsync($"{owner.Route}/console", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>The activity entry names the service but holds no address.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ActivityEntry_HoldsNoAddressAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "srv-console-audit", FakeVirtualServerModules.WithConsole);

        (await owner.Http.PostAsync($"{owner.Route}/console", null)).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var entries = await context.ActivityLogs.AsNoTracking().Where(l => l.ClientId == owner.ClientId).Select(l => l.Description).ToListAsync();
        var entry = entries.Should().ContainSingle(d => d.StartsWith("Opened the console", StringComparison.Ordinal)).Which;
        entry.Should().Contain($"#{owner.ServiceId}").And.NotContain("console.example.test").And.NotContain("session");
    }

    /// <summary>An address the gateway refused (it is an upstream failure) leaves nothing in the activity log.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefusedAddress_IsNotWrittenToTheActivityLogAsync()
    {
        var gateway = new FakeVirtualServerGateway
        {
            FailWith = new Innovayse.Hostpanel.Domain.DomainRuleException(HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED, "refused"),
        };
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "srv-console-refused", FakeVirtualServerModules.WithConsole);

        var response = await owner.Http.PostAsync($"{owner.Route}/console", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await context.ActivityLogs.AsNoTracking().AnyAsync(l => l.ClientId == owner.ClientId)).Should().BeFalse();
    }
}
