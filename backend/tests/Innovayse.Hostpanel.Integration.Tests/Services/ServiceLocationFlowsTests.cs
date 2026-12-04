using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Servers.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>
/// The location of a virtual server outside the cart: a free trial (<c>POST /api/me/services/trial</c>), a direct order
/// (<c>POST /api/me/services</c>) and a staff import (<c>POST /api/services/existing</c>) resolve it like an order line, and the
/// service reads (<c>GET /api/me/services</c>, <c>GET /api/services/{id}</c>) carry it.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ServiceLocationFlowsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A trial of a product that lets the client choose keeps the chosen location on the service, and both reads show it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Trial_WithAnAllowedLocation_KeepsItOnTheServiceAndTheReadsShowItAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, trial: true, "eu-1", "us-1");
        var client = await ClientOfAsync(host, "trial-location");

        var response = await client.PostAsJsonAsync("/api/me/services/trial", new { productId, locationId = "us-1" });

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var serviceId = await response.Content.ReadFromJsonAsync<int>();
        (await StoredLocationAsync(serviceId)).Should().Be("us-1");
        var mine = await client.GetFromJsonAsync<JsonElement>("/api/me/services");
        mine.EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == serviceId)
            .GetProperty("locationId").GetString().Should().Be("us-1");
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host.Web);
        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/services/{serviceId}");
        detail.GetProperty("locationId").GetString().Should().Be("us-1");
    }

    /// <summary>A trial of a product with one fixed location takes it without the client choosing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Trial_FixedLocation_TakesItAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, trial: true, "eu-1");
        var client = await ClientOfAsync(host, "trial-fixed");

        var response = await client.PostAsJsonAsync("/api/me/services/trial", new { productId });

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await StoredLocationAsync(await response.Content.ReadFromJsonAsync<int>())).Should().Be("eu-1");
    }

    /// <summary>A trial with a location the product does not allow, or with none when it asks for one, is refused and creates nothing.</summary>
    /// <param name="chosen">The location the client sends, or null for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("ap-1")]
    public async Task Trial_LocationNotOffered_IsRefusedAsync(string? chosen)
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, trial: true, "eu-1", "us-1");
        var client = await ClientOfAsync(host, "trial-refused");

        var response = await client.PostAsJsonAsync("/api/me/services/trial", new { productId, locationId = chosen });

        await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.PRODUCT_LOCATION_INVALID);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await context.ClientServices.AnyAsync(s => s.ProductId == productId)).Should().BeFalse();
    }

    /// <summary>A direct order keeps the chosen location like a checkout line, and refuses one the product does not allow.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task DirectOrder_ResolvesTheLocationLikeAnOrderLineAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, trial: false, "eu-1", "us-1");
        var client = await ClientOfAsync(host, "direct-location");

        var kept = await client.PostAsJsonAsync(
            "/api/me/services", new { productId, billingCycle = nameof(BillingCycle.Monthly), locationId = "eu-1" });
        var refused = await client.PostAsJsonAsync(
            "/api/me/services", new { productId, billingCycle = nameof(BillingCycle.Monthly), locationId = "ap-1" });

        kept.StatusCode.Should().Be(HttpStatusCode.Created, await kept.Content.ReadAsStringAsync());
        (await StoredLocationAsync(await kept.Content.ReadFromJsonAsync<int>())).Should().Be("eu-1");
        await OrdersTestSeeds.AssertCodeAsync(refused, HostpanelErrorCodes.PRODUCT_LOCATION_INVALID);
    }

    /// <summary>A staff import with a location the product does not allow is refused before the server is even looked up.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Import_LocationNotOffered_IsRefusedAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, trial: false, "eu-1", "us-1");
        var (_, clientId, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "import-location");
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host.Web);

        var response = await admin.PostAsJsonAsync("/api/services/existing", new
        {
            clientId,
            productId,
            billingCycle = nameof(BillingCycle.Monthly),
            recurringAmount = 10m,
            serverId = int.MaxValue,
            domain = $"import-{Guid.NewGuid():N}.example.test",
            username = "importuser",
            startedAt = (DateTimeOffset?)null,
            locationId = "ap-1",
        });

        await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.PRODUCT_LOCATION_INVALID);
    }

    /// <summary>
    /// Seeds an active virtual server product on the plan every fake location offers, priced in USD, whose server group holds one
    /// server of the fake virtual server module resolving to the host's gateway, allowing the given locations.
    /// </summary>
    /// <param name="host">The host whose gateway the server resolves to.</param>
    /// <param name="trial">Whether the product offers a free trial.</param>
    /// <param name="locationIds">The locations the product allows.</param>
    /// <returns>The product's id.</returns>
    private async Task<int> SeedVpsProductAsync(VirtualServerHost host, bool trial, params string[] locationIds)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var serverGroup = ServerGroup.Create($"loc-grp-{Guid.NewGuid():N}", ServerFillType.LeastFull);
        context.ServerGroups.Add(serverGroup);
        var productGroup = ProductGroup.Create($"loc-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(productGroup);
        await context.SaveChangesAsync(CancellationToken.None);

        var server = await ServersTestSeeds.AddServerAsync(
            context, $"loc-{Guid.NewGuid():N}", "vps.example.test", FakeVirtualServerModules.Plain);
        server.AssignToGroup(serverGroup.Id);
        FakeVirtualServerGatewayFactory.Register(server.Name, host.Gateway);

        var product = Product.Create(
            productGroup.Id, "VPS", null, null, null, "Small", ProductType.Vps, 0m, 0m, TestMoments.Seeded, serverGroupId: serverGroup.Id);
        product.SetPrice("USD", BillingCycle.Monthly, 10m);
        product.SetLocations(locationIds);
        if (trial)
        {
            product.ConfigureTrial(new ProductTrial(true, 14, true, [3, 1], 3));
        }

        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);
        return product.Id;
    }

    /// <summary>Registers a client with a verified email and gives the test a client of the derived host carrying its token.</summary>
    /// <param name="host">The derived host the client talks to.</param>
    /// <param name="label">A short label folded into the unique email.</param>
    /// <returns>The signed-in client of <paramref name="host"/>.</returns>
    private async Task<HttpClient> ClientOfAsync(VirtualServerHost host, string label)
    {
        var registered = await ClientsTestSeeds.RegisterClientAsync(factory, label, emailVerified: true);
        var http = host.Web.CreateClient();
        http.DefaultRequestHeaders.Authorization = registered.Client.DefaultRequestHeaders.Authorization;
        return http;
    }

    /// <summary>Reads the location stored on a service.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The location id, or null for none.</returns>
    private async Task<string?> StoredLocationAsync(int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return (await context.ClientServices.AsNoTracking().SingleAsync(s => s.Id == serviceId)).LocationId;
    }
}
