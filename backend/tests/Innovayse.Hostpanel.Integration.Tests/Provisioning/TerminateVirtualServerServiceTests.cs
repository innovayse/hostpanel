using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Services.Commands.TerminateService;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// The terminate use case for a service on a virtual server platform that may remove the server later: the platform's answer decides
/// whether the service carries a removal date, the service is terminated for billing either way, and a terminate the platform
/// already has is never sent again.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class TerminateVirtualServerServiceTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>
    /// A platform that schedules the removal answers a date: the service is terminated now and keeps the date for staff.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_WhenThePlatformSchedulesTheRemoval_TerminatesNowAndStoresTheDateAsync()
    {
        var removal = TestMoments.Seeded.AddMonths(1);
        var gateway = new FakeVirtualServerGateway { TerminateAnswer = new AccountTermination(removal) };
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var scenario = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "terminate-scheduled");

        var result = await TerminateAsync(host, scenario.ServiceId);

        result.IsSuccess.Should().BeTrue();
        gateway.Received.OfType<TerminateAccountOrder>().Should().ContainSingle().Which.ServiceId.Should().Be(scenario.ServiceId);
        var service = await ReadServiceAsync(scenario.ServiceId);
        service.Status.Should().Be(ServiceStatus.Terminated);
        service.TerminatedAt.Should().NotBeNull();
        service.PlatformRemovalScheduledAt.Should().Be(removal);
    }

    /// <summary>
    /// A second terminate of a service whose removal is scheduled is refused before the platform is asked, so the platform sees one terminate.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_Again_DoesNotAskThePlatformAsync()
    {
        var removal = TestMoments.Seeded.AddMonths(1);
        var gateway = new FakeVirtualServerGateway { TerminateAnswer = new AccountTermination(removal) };
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var scenario = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "terminate-twice");
        (await TerminateAsync(host, scenario.ServiceId)).IsSuccess.Should().BeTrue();

        var second = await TerminateAsync(host, scenario.ServiceId);

        second.IsFailure.Should().BeTrue();
        second.ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_TERMINATE_NOT_ALLOWED);
        gateway.Received.OfType<TerminateAccountOrder>().Should().ContainSingle();
        (await ReadServiceAsync(scenario.ServiceId)).PlatformRemovalScheduledAt.Should().Be(removal);
    }

    /// <summary>
    /// A platform that removes the server at once, which is what a plugin without the scheduled terminate answers, leaves no date.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_WhenThePlatformRemovesAtOnce_TerminatesWithNoDateAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var scenario = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "terminate-plain");

        var result = await TerminateAsync(host, scenario.ServiceId);

        result.IsSuccess.Should().BeTrue();
        var service = await ReadServiceAsync(scenario.ServiceId);
        service.Status.Should().Be(ServiceStatus.Terminated);
        service.PlatformRemovalScheduledAt.Should().BeNull();
    }

    /// <summary>Sends the terminate command through the host's bus.</summary>
    /// <param name="host">The host whose gateways are scripted.</param>
    /// <param name="serviceId">The service to terminate.</param>
    /// <returns>The use case's result.</returns>
    private static async Task<Result> TerminateAsync(VirtualServerHost host, int serviceId)
    {
        using var scope = host.Web.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Result>(new TerminateServiceCommand(serviceId), CancellationToken.None);
    }

    /// <summary>Reads the service as stored.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The stored service row, read without tracking.</returns>
    private async Task<Domain.Services.ClientService> ReadServiceAsync(int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.ClientServices.AsNoTracking().FirstAsync(s => s.Id == serviceId, CancellationToken.None);
    }
}
