using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>
/// Integration tests for the client routes of a service that is a plugin's offer bought once: it says so, and has
/// no password, SSH or cancellation to manage.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class MyOneOffServiceTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The list marks the service as a plugin's offer.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task MyServices_MarksAPluginOfferAsync()
    {
        var (http, serviceId) = await SeedAsync("oneoff-list");

        var services = await http.GetFromJsonAsync<JsonElement>("/api/me/services");

        var service = services.EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == serviceId);
        service.GetProperty("isPluginOffer").GetBoolean().Should().BeTrue();
    }

    /// <summary>There is nothing running to cancel.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Cancel_Returns409Async()
    {
        var (http, serviceId) = await SeedAsync("oneoff-cancel");

        var response = await http.PostAsJsonAsync(
            $"/api/me/services/{serviceId}/cancel", new { type = "EndOfBillingPeriod", reason = "done" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await DomainsTestSeeds.ReadErrorCodeAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_ONE_TIME_NOTHING_TO_MANAGE);
    }

    /// <summary>There is no hosting account whose password could change.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ChangePassword_Returns409Async()
    {
        var (http, serviceId) = await SeedAsync("oneoff-password");

        var response = await http.PostAsJsonAsync(
            $"/api/me/services/{serviceId}/change-password", new { newPassword = "N3wPassw0rd!" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await DomainsTestSeeds.ReadErrorCodeAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_ONE_TIME_NOTHING_TO_MANAGE);
    }

    /// <summary>SSH access is not supported for it.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SshAccess_IsUnsupportedAsync()
    {
        var (http, serviceId) = await SeedAsync("oneoff-ssh");

        var access = await http.GetFromJsonAsync<JsonElement>($"/api/me/services/{serviceId}/ssh");

        access.GetProperty("state").GetString().Should().Be("Unsupported");
    }

    /// <summary>Registers a client who owns one bought pack.</summary>
    /// <param name="label">A label folded into the unique email.</param>
    /// <returns>The signed-in client and the service's id.</returns>
    private async Task<(HttpClient Http, int ServiceId)> SeedAsync(string label)
    {
        var (http, clientId) = await DomainsTestSeeds.RegisterOwnerAsync(factory, label);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var group = ProductGroup.Create($"packs-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(group);
        await context.SaveChangesAsync(CancellationToken.None);

        var product = Product.Create(group.Id, "Pack", null, null, null, null, ProductType.Digital, 0m, 0m, TestMoments.Seeded);
        product.OfferAsPluginSale("seller", $"pack-{Guid.NewGuid():N}"[..20]);
        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);

        var service = ClientService.CreateOrdered(
            clientId, product.Id, BillingCycle.Monthly, null, 9m, 9m, null, null, TestMoments.Seeded, isOneTime: true);
        context.ClientServices.Add(service);
        await context.SaveChangesAsync(CancellationToken.None);

        return (http, service.Id);
    }
}
