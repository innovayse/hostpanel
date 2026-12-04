using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>The admin reads of free trials: the list of those ending soon, and the trial filter of the service list.</summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ListExpiringTrialsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Seeds a service ordered with a trial.</summary>
    /// <param name="clientId">The owner.</param>
    /// <param name="days">Length of the trial.</param>
    /// <param name="activatedAgo">How long ago it was activated; null leaves it waiting for setup.</param>
    /// <param name="convert">Whether the trial is then converted, so it waits for payment.</param>
    /// <returns>The service id.</returns>
    private async Task<int> SeedAsync(int clientId, int days, TimeSpan? activatedAgo, bool convert = false)
    {
        using var scope = factory.Services.CreateScope();
        var ids = await ServicesTestSeeds.SeedClientAndProductAsync(scope, 10m);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var now = DateTimeOffset.UtcNow;
        var service = ClientService.CreateOrdered(
            clientId, ids.ProductId, BillingCycle.Monthly, null, 0m, 10m, null, null, now, trial: new ProductTrial(true, days, true, [], 3));
        context.ClientServices.Add(service);
        await context.SaveChangesAsync(CancellationToken.None);
        if (activatedAgo is { } ago)
        {
            service.ActivateDigital(now - ago);
        }

        if (convert)
        {
            service.BeginTrialConversion(now);
        }

        await context.SaveChangesAsync(CancellationToken.None);
        return service.Id;
    }

    /// <summary>Only running trials ending within a week are listed, the soonest first, with an overdue one among them.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ExpiringTrials_AreTheRunningOnesEndingWithinAWeekSoonestFirstAsync()
    {
        var clientId = (await ClientsTestSeeds.RegisterClientAsync(factory, "expiring-trials")).ClientId;
        var inSixDays = await SeedAsync(clientId, 6, TimeSpan.Zero);
        var overdue = await SeedAsync(clientId, 14, TimeSpan.FromDays(14) + TimeSpan.FromHours(1));
        await SeedAsync(clientId, 8, TimeSpan.Zero);
        await SeedAsync(clientId, 3, TimeSpan.Zero, convert: true);
        await SeedAsync(clientId, 3, null);
        var client = await ServicesTestSeeds.AdminClientAsync(factory);

        using var body = JsonDocument.Parse(await client.GetStringAsync("/api/services/trials/expiring?pageSize=100"));

        var mine = body.RootElement.GetProperty("items").EnumerateArray()
            .Where(t => t.GetProperty("clientId").GetInt32() == clientId)
            .ToList();
        mine.Select(t => t.GetProperty("serviceId").GetInt32()).Should().Equal(overdue, inSixDays);
        mine.Select(t => t.GetProperty("trialDaysLeft").GetInt32()).Should().Equal(0, 6);
    }

    /// <summary>The trial filter of the service list returns only that state, counted before paging.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ServiceList_FilteredByTrialStatus_ReturnsOnlyThatStateAsync()
    {
        var clientId = (await ClientsTestSeeds.RegisterClientAsync(factory, "trial-filter")).ClientId;
        await SeedAsync(clientId, 6, TimeSpan.Zero);
        var awaiting = await SeedAsync(clientId, 6, TimeSpan.Zero, convert: true);
        var client = await ServicesTestSeeds.AdminClientAsync(factory);

        var response = await client.GetAsync($"/api/services?page=1&pageSize=1&clientId={clientId}&trialStatus=AwaitingPayment");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().Contain("\"totalCount\":1").And.Contain($"\"id\":{awaiting}");
    }

    /// <summary>A number that names no trial state is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ServiceList_WithAnUnknownTrialStatus_IsRefusedAsync()
    {
        var client = await ServicesTestSeeds.AdminClientAsync(factory);

        var response = await client.GetAsync("/api/services?page=1&pageSize=10&trialStatus=99");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
