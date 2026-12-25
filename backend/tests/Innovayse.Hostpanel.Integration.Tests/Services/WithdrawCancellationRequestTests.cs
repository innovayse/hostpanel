using System.Net;
using System.Net.Http.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Services.Commands.CancelService;
using Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>
/// Integration tests for withdrawing an end-of-period cancellation request: the termination the request switched on is
/// switched off again, a termination staff set stays, the request row is kept as withdrawn, and a client may only withdraw
/// their own request.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class WithdrawCancellationRequestTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Withdrawing a request that switched the termination on switches it off with its reason and keeps the row as withdrawn.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Withdraw_SwitchesOffATerminationTheRequestSwitchedOn()
    {
        var serviceId = await ServicesTestSeeds.SeedServiceAsync(factory, ServiceStatus.Active);
        using var scope = factory.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        (await bus.InvokeAsync<Result>(
            new CancelServiceCommand(serviceId, CancellationType.EndOfBillingPeriod, "Moving elsewhere"), CancellationToken.None))
            .IsSuccess.Should().BeTrue();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var requestId = (await context.CancellationRequests.AsNoTracking().FirstAsync(r => r.ServiceId == serviceId, CancellationToken.None)).Id;

        var outcome = await bus.InvokeAsync<Result>(new WithdrawCancellationRequestCommand(requestId), CancellationToken.None);

        outcome.IsSuccess.Should().BeTrue();
        using var check = factory.Services.CreateScope();
        var checkContext = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var service = await checkContext.ClientServices.AsNoTracking().FirstAsync(s => s.Id == serviceId, CancellationToken.None);
        service.AutoTerminateEndOfCycle.Should().BeFalse();
        service.AutoTerminateReason.Should().BeNull();
        var request = await checkContext.CancellationRequests.AsNoTracking().FirstAsync(r => r.Id == requestId, CancellationToken.None);
        request.Status.Should().Be(CancellationStatus.Withdrawn);
    }

    /// <summary>A termination staff set before the request stays on, with staff's reason, after the request is withdrawn.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Withdraw_KeepsATerminationStaffSetBefore_AndItsReason()
    {
        var serviceId = await ServicesTestSeeds.SeedServiceAsync(factory, ServiceStatus.Active);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var staffService = await context.ClientServices.FirstAsync(s => s.Id == serviceId, CancellationToken.None);
        staffService.ConfigureAutomation(
            staffService.AutoRenew, staffService.OverrideAutoSuspend, staffService.SuspendUntil, autoTerminateEndOfCycle: true, autoTerminateReason: "Staff decision");
        await context.SaveChangesAsync(CancellationToken.None);

        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        (await bus.InvokeAsync<Result>(
            new CancelServiceCommand(serviceId, CancellationType.EndOfBillingPeriod, "Client reason"), CancellationToken.None))
            .IsSuccess.Should().BeTrue();
        var requestId = (await context.CancellationRequests.AsNoTracking().FirstAsync(r => r.ServiceId == serviceId, CancellationToken.None)).Id;

        (await bus.InvokeAsync<Result>(new WithdrawCancellationRequestCommand(requestId), CancellationToken.None)).IsSuccess.Should().BeTrue();

        using var check = factory.Services.CreateScope();
        var service = await check.ServiceProvider.GetRequiredService<IHostpanelDbContext>().ClientServices.AsNoTracking()
            .FirstAsync(s => s.Id == serviceId, CancellationToken.None);
        service.AutoTerminateEndOfCycle.Should().BeTrue();
        service.AutoTerminateReason.Should().Be("Staff decision");
    }

    /// <summary>Cancelling does not overwrite the reason staff entered with the client's reason.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CancelService_DoesNotOverwriteAStaffReason()
    {
        var serviceId = await ServicesTestSeeds.SeedServiceAsync(factory, ServiceStatus.Active);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var staffService = await context.ClientServices.FirstAsync(s => s.Id == serviceId, CancellationToken.None);
        staffService.ConfigureAutomation(
            staffService.AutoRenew, staffService.OverrideAutoSuspend, staffService.SuspendUntil, autoTerminateEndOfCycle: true, autoTerminateReason: "Staff decision");
        await context.SaveChangesAsync(CancellationToken.None);

        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        (await bus.InvokeAsync<Result>(
            new CancelServiceCommand(serviceId, CancellationType.EndOfBillingPeriod, "Client reason"), CancellationToken.None))
            .IsSuccess.Should().BeTrue();

        using var check = factory.Services.CreateScope();
        var checkContext = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var service = await checkContext.ClientServices.AsNoTracking().FirstAsync(s => s.Id == serviceId, CancellationToken.None);
        service.AutoTerminateReason.Should().Be("Staff decision");
        (await checkContext.CancellationRequests.AsNoTracking().FirstAsync(r => r.ServiceId == serviceId, CancellationToken.None))
            .SetAutoTerminate.Should().BeFalse();
    }

    /// <summary>Withdrawing writes one activity line naming the request, in the same save.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Withdraw_WritesAnActivityLine()
    {
        var serviceId = await ServicesTestSeeds.SeedServiceAsync(factory, ServiceStatus.Active);
        using var scope = factory.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        await bus.InvokeAsync<Result>(
            new CancelServiceCommand(serviceId, CancellationType.EndOfBillingPeriod, null), CancellationToken.None);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var requestId = (await context.CancellationRequests.AsNoTracking().FirstAsync(r => r.ServiceId == serviceId, CancellationToken.None)).Id;

        await bus.InvokeAsync<Result>(new WithdrawCancellationRequestCommand(requestId), CancellationToken.None);

        using var check = factory.Services.CreateScope();
        (await check.ServiceProvider.GetRequiredService<AppDbContext>().ActivityLogs.AsNoTracking()
            .AnyAsync(l => l.Description == $"Withdrew cancellation request #{requestId} of service #{serviceId}", CancellationToken.None))
            .Should().BeTrue();
    }

    /// <summary>A request that is already withdrawn cannot be withdrawn again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Withdraw_ARequestThatIsNotOpenIsNotFound()
    {
        var serviceId = await ServicesTestSeeds.SeedServiceAsync(factory, ServiceStatus.Active);
        using var scope = factory.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        await bus.InvokeAsync<Result>(
            new CancelServiceCommand(serviceId, CancellationType.EndOfBillingPeriod, null), CancellationToken.None);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var requestId = (await context.CancellationRequests.AsNoTracking().FirstAsync(r => r.ServiceId == serviceId, CancellationToken.None)).Id;
        await bus.InvokeAsync<Result>(new WithdrawCancellationRequestCommand(requestId), CancellationToken.None);

        var again = await bus.InvokeAsync<Result>(new WithdrawCancellationRequestCommand(requestId), CancellationToken.None);

        again.ErrorCode.Should().Be(HostpanelErrorCodes.CANCELLATION_REQUEST_NOT_FOUND);
    }

    /// <summary>A client withdraws the open request of their own service: 204.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientWithdraw_OfOwnRequest_Returns204()
    {
        var (owner, ownerClientId) = await ServicesTestSeeds.RegisterOwnerAsync(factory, "withdraw-cancel-owner");
        var serviceId = await ServicesTestSeeds.SeedPendingServiceAsync(factory, ownerClientId);
        (await owner.PostAsJsonAsync(
            $"/api/me/services/{serviceId}/cancel", new { type = nameof(CancellationType.EndOfBillingPeriod), reason = (string?)null }))
            .EnsureSuccessStatusCode();

        var response = await owner.DeleteAsync($"/api/me/services/{serviceId}/cancellation");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>Another client's service answers 404 and its request stays open.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientWithdraw_OfAnotherClientsRequest_Returns404()
    {
        var (owner, ownerClientId) = await ServicesTestSeeds.RegisterOwnerAsync(factory, "withdraw-cancel-victim");
        var serviceId = await ServicesTestSeeds.SeedPendingServiceAsync(factory, ownerClientId);
        (await owner.PostAsJsonAsync(
            $"/api/me/services/{serviceId}/cancel", new { type = nameof(CancellationType.EndOfBillingPeriod), reason = (string?)null }))
            .EnsureSuccessStatusCode();
        var (other, _) = await ServicesTestSeeds.RegisterOwnerAsync(factory, "withdraw-cancel-other");

        var response = await other.DeleteAsync($"/api/me/services/{serviceId}/cancellation");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ServicesTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().CancellationRequests.AsNoTracking()
            .AnyAsync(r => r.ServiceId == serviceId && r.Status == CancellationStatus.Open, CancellationToken.None)).Should().BeTrue();
    }
}
