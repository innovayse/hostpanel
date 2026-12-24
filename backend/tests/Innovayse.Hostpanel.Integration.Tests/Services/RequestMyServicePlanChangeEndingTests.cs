using System.Net;
using System.Net.Http.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Services.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>
/// Integration tests for <c>POST /api/me/services/{id}/plan-change</c> on a service that ends at its period end: the plan
/// change is refused, so no request or invoice outlives the service.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class RequestMyServicePlanChangeEndingTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The route of the plan change of a service.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The route.</returns>
    private static string RouteOf(int serviceId) => $"/api/me/services/{serviceId}/plan-change";

    /// <summary>A service with an open End of Billing Period cancellation cannot change plan.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AnOpenCancellationExists_Returns409AndRaisesNoRequest()
    {
        var (owner, clientId) = await ServicesTestSeeds.RegisterOwnerAsync(factory, "plan-ending");
        var seeded = await ServiceChangeTestSeeds.SeedServiceAsync(factory, clientId, 10m, 20m);
        await ServicesTestSeeds.SeedCancellationRequestsAsync(
            factory, seeded.ServiceId, [(CancellationType.EndOfBillingPeriod, "Leaving", false)]);

        var response = await owner.PostAsJsonAsync(RouteOf(seeded.ServiceId), new { toProductId = seeded.ToProductId });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ServicesTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.CANCELLATION_ALREADY_PENDING);
        (await ServiceChangeTestSeeds.ReadServiceAsync(factory, seeded.ServiceId)).ProductId.Should().Be(seeded.FromProductId);
    }

    /// <summary>A cancellation that was closed no longer stops a plan change.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AClosedCancellation_DoesNotStopThePlanChange()
    {
        var (owner, clientId) = await ServicesTestSeeds.RegisterOwnerAsync(factory, "plan-closed-cancel");
        var seeded = await ServiceChangeTestSeeds.SeedServiceAsync(factory, clientId, 10m, 20m);
        await ServicesTestSeeds.SeedCancellationRequestsAsync(
            factory, seeded.ServiceId, [(CancellationType.EndOfBillingPeriod, "Changed my mind", true)]);

        var response = await owner.PostAsJsonAsync(RouteOf(seeded.ServiceId), new { toProductId = seeded.ToProductId });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
