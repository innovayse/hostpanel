using System.Net;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>POST api/me/services/{id}/server/start|stop|reboot</c>: one command with the action as data, answered 204, asked of the platform
/// with the service's own reference, and written to the client's activity log only when it succeeded.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class MyServerPowerActionTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Each route runs its own power action with the service's reference and writes one activity entry.</summary>
    /// <param name="segment">The route segment.</param>
    /// <param name="action">The power action it stands for.</param>
    /// <param name="logged">What the activity entry says.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("start", VirtualServerPowerAction.Start, "Started")]
    [InlineData("stop", VirtualServerPowerAction.Stop, "Stopped")]
    [InlineData("reboot", VirtualServerPowerAction.Reboot, "Restarted")]
    public async Task Route_RunsItsActionOnTheServicesOwnReferenceAsync(string segment, VirtualServerPowerAction action, string logged)
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), $"srv-power-{segment}");

        var response = await owner.Http.PostAsync($"{owner.Route}/{segment}", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var reference = await VirtualServerTestSeeds.ReferenceOfAsync(factory, owner.ServiceId);
        gateway.Received.Should().ContainSingle().Which.Should().Be(new VirtualServerPowerOrder(owner.ServiceId, reference, action));
        (await ActivityOfAsync(owner.ClientId)).Should().ContainSingle(d => d.StartsWith(logged, StringComparison.Ordinal) && d.Contains($"#{owner.ServiceId}", StringComparison.Ordinal));
    }

    /// <summary>A refused action leaves no activity entry: the log says what happened, not what was tried.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefusedAction_IsNotWrittenToTheActivityLogAsync()
    {
        var gateway = new FakeVirtualServerGateway { FailWith = new DomainRuleException("PANEL_OPERATION_NOT_SUPPORTED", "no") };
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-power-refused");

        var response = await owner.Http.PostAsync($"{owner.Route}/reboot", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ActivityOfAsync(owner.ClientId)).Should().BeEmpty();
    }

    /// <summary>The forced power off runs its own operation when the plugin supports it and the product allows it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ForcePowerOff_WhenPluginAndProductAllow_RunsThePowerOffAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(
            factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-poweroff-ok", FakeVirtualServerModules.WithForcePowerOff);
        await VirtualServerTestSeeds.AllowClientForcePowerOffAsync(factory, owner.ServiceId);

        var response = await owner.Http.PostAsync($"{owner.Route}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var reference = await VirtualServerTestSeeds.ReferenceOfAsync(factory, owner.ServiceId);
        gateway.Received.Should().ContainSingle().Which.Should().Be(new VirtualServerOrder(owner.ServiceId, reference));
        (await ActivityOfAsync(owner.ClientId)).Should().ContainSingle(d => d.StartsWith("Forced the power off", StringComparison.Ordinal) && d.Contains($"#{owner.ServiceId}", StringComparison.Ordinal));
    }

    /// <summary>A product that does not allow its clients the forced power off refuses it, and the platform is never asked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ForcePowerOff_WhenTheProductDoesNotAllowIt_IsRefusedAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(
            factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-poweroff-product", FakeVirtualServerModules.WithForcePowerOff);

        var response = await owner.Http.PostAsync($"{owner.Route}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        gateway.Received.Should().BeEmpty();
        (await ActivityOfAsync(owner.ClientId)).Should().BeEmpty();
    }

    /// <summary>A plugin that does not declare the capability refuses the forced power off even when the product allows it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ForcePowerOff_WhenThePluginDoesNotSupportIt_IsRefusedAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-poweroff-plugin");
        await VirtualServerTestSeeds.AllowClientForcePowerOffAsync(factory, owner.ServiceId);

        var response = await owner.Http.PostAsync($"{owner.Route}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>Reads what the client's activity log says about their virtual server.</summary>
    /// <param name="clientId">The client.</param>
    /// <returns>The descriptions of the entries about a virtual server.</returns>
    private async Task<IReadOnlyList<string>> ActivityOfAsync(int clientId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.ActivityLogs.AsNoTracking()
            .Where(l => l.ClientId == clientId && l.Description.Contains("virtual server"))
            .Select(l => l.Description)
            .ToListAsync();
    }
}
