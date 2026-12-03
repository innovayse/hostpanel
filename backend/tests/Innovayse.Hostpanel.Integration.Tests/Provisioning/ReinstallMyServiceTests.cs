using System.Net;
using System.Net.Http.Headers;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallService;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// Integration tests for <c>POST /api/me/services/{id}/reinstall</c>: a client reinstalls their own service only when its
/// product lets a client do so.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ReinstallMyServiceTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The owner of a service whose product does not let a client reinstall is refused with 403 <c>SERVICE_REINSTALL_FORBIDDEN</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reinstall_ProductDoesNotAllowClients_Returns403WithServiceReinstallForbidden()
    {
        var http = factory.CreateClient();
        var adminToken = await factory.GetAdminTokenAsync();
        var (serviceId, ownerToken) = await ProvisioningTestSeeds.SeedOwnedServiceAsync(factory, http, adminToken);
        (await http.PostAsync($"/api/provisioning/{serviceId}/provision", null)).EnsureSuccessStatusCode();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var response = await http.PostAsync($"/api/me/services/{serviceId}/reinstall", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_REINSTALL_FORBIDDEN);
    }

    /// <summary>Reinstalling without authentication is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reinstall_Returns401_WithoutAuthAsync()
    {
        var http = factory.CreateClient();

        var response = await http.PostAsync($"/api/me/services/{ProvisioningTestSeeds.NoSuchServiceId}/reinstall", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>A suspended (unpaid) service is never wiped: the reinstall is refused with <c>SERVICE_NOT_ACTIVE</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StaffReinstall_SuspendedService_IsRefusedWithServiceNotActiveAsync()
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var seeded = await ProvisioningTestSeeds.SeedActiveServiceAsync(context);
        var service = await context.ClientServices.SingleAsync(s => s.Id == seeded.ServiceId);
        service.Suspend(TestMoments.Seeded, "unpaid", hostingAlreadyUpdated: true);
        await context.SaveChangesAsync(CancellationToken.None);

        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var outcome = await bus.InvokeAsync<Result>(new ReinstallServiceCommand(seeded.ServiceId), CancellationToken.None);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_NOT_ACTIVE);
    }

    /// <summary>
    /// A second wipe of the same service while the first runs is refused without running it, so a double click cannot start two
    /// reinstalls.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task WipeGuard_WhileAWipeRuns_RefusesASecondOneAsync()
    {
        using var scope = factory.Services.CreateScope();
        var guard = scope.ServiceProvider.GetRequiredService<ServiceWipeGuard>();
        var busy = Result.FailureCode(HostpanelErrorCodes.SERVICE_WIPE_ALREADY_RUNNING);
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);
        var secondRan = false;

        var outcome = await guard.RunAsync(
            serviceId,
            async () =>
            {
                using var inner = factory.Services.CreateScope();
                var second = await inner.ServiceProvider.GetRequiredService<ServiceWipeGuard>().RunAsync(
                    serviceId,
                    () =>
                    {
                        secondRan = true;
                        return Task.FromResult(Result.Success());
                    },
                    busy,
                    CancellationToken.None);
                return second;
            },
            busy,
            CancellationToken.None);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_WIPE_ALREADY_RUNNING);
        secondRan.Should().BeFalse();
    }

    /// <summary>A successful wipe keeps the service closed for the cool-down; a failed one frees it at once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task WipeGuard_AfterSuccess_CoolsDown_AfterFailure_FreesAsync()
    {
        using var scope = factory.Services.CreateScope();
        var guard = scope.ServiceProvider.GetRequiredService<ServiceWipeGuard>();
        var busy = Result.FailureCode(HostpanelErrorCodes.SERVICE_WIPE_ALREADY_RUNNING);
        var failedId = Random.Shared.Next(1_000_000, int.MaxValue);
        var succeededId = failedId == int.MaxValue ? failedId - 1 : failedId + 1;

        (await guard.RunAsync(failedId, () => Task.FromResult(Result.FailureCode("SOME_UPSTREAM_FAILED")), busy, CancellationToken.None))
            .ErrorCode.Should().Be("SOME_UPSTREAM_FAILED");
        (await guard.RunAsync(failedId, () => Task.FromResult(Result.Success()), busy, CancellationToken.None))
            .IsSuccess.Should().BeTrue("a failed wipe frees the service so the client can try again");
        (await guard.RunAsync(failedId, () => Task.FromResult(Result.Success()), busy, CancellationToken.None))
            .ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_WIPE_ALREADY_RUNNING, "a successful wipe cools down");

        (await guard.RunAsync(succeededId, () => Task.FromResult(Result.Success()), busy, CancellationToken.None)).IsSuccess.Should().BeTrue();
    }
}
