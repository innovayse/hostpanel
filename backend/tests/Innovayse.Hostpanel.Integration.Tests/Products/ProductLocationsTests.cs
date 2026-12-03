using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Application.Provisioning.Queries.ResolveOrderLocation;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Servers.Enums;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Products;

/// <summary>
/// The locations a virtual server product may be created in: stored through <c>POST /api/products</c> and <c>PUT /api/products/{id}</c>,
/// offered to the client by <c>GET /api/public/products/{id}/locations</c> as the platform still lists them for the product's plan,
/// and checked by <c>POST /api/orders</c> before the line keeps the location it resolved; named for staff by
/// <c>GET /api/products/{id}/locations</c> and for a service's owner by <c>GET /api/me/services/{id}/locations</c>, and resolved
/// without the on-sale and platform checks when staff import an existing server.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ProductLocationsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Shared test password for every guest the tests order as.</summary>
    private const string TestPassword = "Pass@123!";

    /// <summary>A product that names no location leaves it to the platform: what every product made before the column reads as.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Product_NamingNoLocation_HasNoneAsync()
    {
        var client = await ProductsTestSeeds.AdminClientAsync(factory);
        var id = await ProductsTestSeeds.CreateProductAsync(client, ProductType.Vps);

        var product = await ProductsTestSeeds.GetProductAsync(client, id);

        product.GetProperty("locationIds").GetArrayLength().Should().Be(0);
    }

    /// <summary>The locations sent on create are stored as written, a repeat and a blank dropped; an update keeps, replaces and clears them.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Product_StoresKeepsReplacesAndClearsTheLocationsAsync()
    {
        var client = await ProductsTestSeeds.AdminClientAsync(factory);
        var groupId = await ProductsTestSeeds.CreateGroupAsync(client);
        var created = await client.PostAsJsonAsync("/api/products", new
        {
            groupId, name = "VPS", type = ProductType.Vps, packageName = "Small", monthlyPrice = 5m, annualPrice = 50m,
            locationIds = new[] { "eu-1", "us-1", "eu-1", " " },
        });
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();
        var stored = await ProductsTestSeeds.GetProductAsync(client, id);

        (await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(null))).EnsureSuccessStatusCode();
        var kept = await ProductsTestSeeds.GetProductAsync(client, id);
        (await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(["us-1"]))).EnsureSuccessStatusCode();
        var replaced = await ProductsTestSeeds.GetProductAsync(client, id);
        (await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody([]))).EnsureSuccessStatusCode();
        var cleared = await ProductsTestSeeds.GetProductAsync(client, id);

        Ids(stored).Should().Equal("eu-1", "us-1");
        Ids(kept).Should().Equal("eu-1", "us-1");
        Ids(replaced).Should().Equal("us-1");
        Ids(cleared).Should().BeEmpty();
    }

    /// <summary>A location id or a list longer than a product keeps is refused as a field error.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Product_LocationsBeyondTheLimits_AreRefusedAsync()
    {
        var client = await ProductsTestSeeds.AdminClientAsync(factory);
        var id = await ProductsTestSeeds.CreateProductAsync(client, ProductType.Vps);

        var longEntry = await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody([new string('x', 201)]));
        var tooMany = await client.PutAsJsonAsync(
            $"/api/products/{id}", UpdateBody(Enumerable.Range(0, 101).Select(i => $"loc-{i}").ToArray()));

        await ProductsTestSeeds.AssertFieldRefusedAsync(longEntry, "locationIds");
        await ProductsTestSeeds.AssertFieldRefusedAsync(tooMany, "locationIds");
    }

    /// <summary>A domain product has nothing provisioned on it, so a location on it is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task DomainProduct_WithALocation_IsRefusedAsync()
    {
        await using var isolated = new IntegrationTestFactory();
        await isolated.InitializeAsync();
        var client = await ProductsTestSeeds.AdminClientAsync(isolated);
        var groupId = await ProductsTestSeeds.CreateGroupAsync(client);

        var response = await client.PostAsJsonAsync("/api/products", new
        {
            groupId, name = "Domain", type = ProductType.Domain, monthlyPrice = 0m, annualPrice = 0m, locationIds = new[] { "eu-1" },
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await ProductsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.PRODUCT_DOMAIN_SHAPE_INVALID);
    }

    /// <summary>
    /// The client is offered the product's locations the platform still lists and that offer the product's plan, in the product's order;
    /// a product with one fixed location or none offers no choice and never asks the platform.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PublicLocations_OfferTheAllowedLocationsThePlatformListsForThePlanAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var small = await SeedVpsProductAsync(host, "Small", "us-1", "eu-1", "gone-1");
        var large = await SeedVpsProductAsync(host, "Large", "eu-1", "us-1");
        var fixedOne = await SeedVpsProductAsync(host, "Small", "eu-1");
        var http = host.Web.CreateClient();

        var smallChoices = await http.GetFromJsonAsync<JsonElement>($"/api/public/products/{small}/locations");
        var largeChoices = await http.GetFromJsonAsync<JsonElement>($"/api/public/products/{large}/locations");
        var asked = host.Gateway.Received.Count;
        var fixedChoices = await http.GetFromJsonAsync<JsonElement>($"/api/public/products/{fixedOne}/locations");

        smallChoices.EnumerateArray().Select(l => l.GetProperty("id").GetString()).Should().Equal("us-1", "eu-1");
        smallChoices[1].GetProperty("name").GetString().Should().Be("Frankfurt, DE");
        largeChoices.EnumerateArray().Select(l => l.GetProperty("id").GetString()).Should().Equal("us-1");
        fixedChoices.GetArrayLength().Should().Be(0);
        host.Gateway.Received.Count.Should().Be(asked);
    }

    /// <summary>A product that is not on sale answers no locations.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PublicLocations_UnknownProduct_IsNotFoundAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());

        var response = await host.Web.CreateClient().GetAsync($"/api/public/products/{int.MaxValue}/locations");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>The location the client chose among the allowed ones is kept on the order line.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PlaceOrder_WithAnAllowedLocation_KeepsItOnTheLineAsync()
    {
        await OrdersTestSeeds.EnableBankTransferAsync(factory);
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, "Small", "eu-1", "us-1");

        var response = await PlaceAsync(host, productId, "us-1");

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await StoredLocationAsync(response)).Should().Be("us-1");
    }

    /// <summary>A product with one fixed location puts it on the line without the client choosing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PlaceOrder_FixedLocation_PutsItOnTheLineAsync()
    {
        await OrdersTestSeeds.EnableBankTransferAsync(factory);
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, "Small", "eu-1");

        var response = await PlaceAsync(host, productId, null);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await StoredLocationAsync(response)).Should().Be("eu-1");
    }

    /// <summary>
    /// A choice that is missing, outside the allowed set, no longer listed by the platform, or made on a product that offers no choice
    /// is refused before anything is created.
    /// </summary>
    /// <param name="allowed">The locations the product allows, comma separated; empty for none.</param>
    /// <param name="chosen">The location the client sends, or null for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("eu-1,us-1", null)]
    [InlineData("eu-1,us-1", "ap-1")]
    [InlineData("gone-1,us-1", "gone-1")]
    [InlineData("eu-1", "us-1")]
    [InlineData("", "eu-1")]
    public async Task PlaceOrder_LocationNotOffered_IsRefusedAsync(string allowed, string? chosen)
    {
        await OrdersTestSeeds.EnableBankTransferAsync(factory);
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, "Small", allowed.Split(',', StringSplitOptions.RemoveEmptyEntries));

        var response = await PlaceAsync(host, productId, chosen);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.PRODUCT_LOCATION_INVALID);
    }

    /// <summary>
    /// Staff importing an existing server resolve its location on a retired product without asking the platform, the fixed location
    /// and an allowed choice alike, where a client order of the same product is refused as not on sale.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StaffImport_RetiredProduct_ResolvesAnAllowedLocationWithoutThePlatformAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var choosing = await SeedVpsProductAsync(host, "Small", "eu-1", "gone-1");
        var fixedOne = await SeedVpsProductAsync(host, "Small", "eu-1");
        await RetireAsync(choosing);
        await RetireAsync(fixedOne);

        var chosen = await ResolveAsync(host, choosing, "gone-1", LocationResolutionMode.StaffImport);
        var fixedLocation = await ResolveAsync(host, fixedOne, null, LocationResolutionMode.StaffImport);
        var ordered = await ResolveAsync(host, choosing, "eu-1", LocationResolutionMode.ClientOrder);

        chosen.Value.Should().Be("gone-1");
        fixedLocation.Value.Should().Be("eu-1");
        ordered.ErrorCode.Should().Be(HostpanelErrorCodes.PRODUCT_NOT_AVAILABLE);
        host.Gateway.Received.Should().BeEmpty();
    }

    /// <summary>Staff importing an existing server still cannot place it outside the locations the product allows.</summary>
    /// <param name="allowed">The locations the product allows, comma separated.</param>
    /// <param name="chosen">The location staff send, or null for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("eu-1,us-1", "ap-1")]
    [InlineData("eu-1,us-1", null)]
    [InlineData("eu-1", "us-1")]
    public async Task StaffImport_LocationNotAllowed_IsRefusedAsync(string allowed, string? chosen)
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, "Small", allowed.Split(','));
        await RetireAsync(productId);

        var resolved = await ResolveAsync(host, productId, chosen, LocationResolutionMode.StaffImport);

        resolved.ErrorCode.Should().Be(HostpanelErrorCodes.PRODUCT_LOCATION_INVALID);
    }

    /// <summary>
    /// Staff read the names of every location a product allows, a fixed one and a retired product's included, a location the platform
    /// no longer lists named by its id; a product allowing none answers empty without asking the platform.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AdminLocationNames_NameEveryAllowedLocationAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var fixedOne = await SeedVpsProductAsync(host, "Large", "eu-1");
        var retired = await SeedVpsProductAsync(host, "Small", "us-1", "gone-1");
        var none = await SeedVpsProductAsync(host, "Small");
        await RetireAsync(retired);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host.Web);

        var fixedNames = await admin.GetFromJsonAsync<JsonElement>($"/api/products/{fixedOne}/locations");
        var retiredNames = await admin.GetFromJsonAsync<JsonElement>($"/api/products/{retired}/locations");
        var asked = host.Gateway.Received.Count;
        var noneNames = await admin.GetFromJsonAsync<JsonElement>($"/api/products/{none}/locations");

        fixedNames.EnumerateArray().Select(l => l.GetProperty("name").GetString()).Should().Equal("Frankfurt, DE");
        retiredNames.EnumerateArray().Select(l => l.GetProperty("id").GetString()).Should().Equal("us-1", "gone-1");
        retiredNames.EnumerateArray().Select(l => l.GetProperty("name").GetString()).Should().Equal("Newark, US", "gone-1");
        noneNames.GetArrayLength().Should().Be(0);
        host.Gateway.Received.Count.Should().Be(asked);
    }

    /// <summary>The staff location names are for staff only: an anonymous caller is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AdminLocationNames_Anonymous_IsRefusedAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, "Small", "eu-1");

        var response = await host.Web.CreateClient().GetAsync($"/api/products/{productId}/locations");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// A service's owner reads the names of its product's locations, a fixed one included; somebody else is answered as if the
    /// service did not exist.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task MyServiceLocations_NameTheOwnersFixedLocation_AndHideAForeignServiceAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, "Large", "eu-1");
        var owner = await DomainsTestSeeds.RegisterOwnerAsync(factory, "svc-locations");
        var ownerHttp = host.Web.CreateClient();
        ownerHttp.DefaultRequestHeaders.Authorization = owner.Client.DefaultRequestHeaders.Authorization;
        var stranger = await VirtualServerTestSeeds.StrangerAsync(factory, host, "svc-locations-stranger");
        var serviceId = await SeedServiceAsync(owner.ClientId, productId, "eu-1");

        var names = await ownerHttp.GetFromJsonAsync<JsonElement>($"/api/me/services/{serviceId}/locations");
        var foreign = await stranger.GetAsync($"/api/me/services/{serviceId}/locations");

        names.EnumerateArray().Select(l => l.GetProperty("name").GetString()).Should().Equal("Frankfurt, DE");
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await OrdersTestSeeds.AssertCodeAsync(foreign, HostpanelErrorCodes.SERVICE_NOT_FOUND);
    }

    /// <summary>Takes a product off sale, the way staff retire one.</summary>
    /// <param name="productId">The product.</param>
    /// <returns>A task that completes once the product is saved.</returns>
    private async Task RetireAsync(int productId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var product = await context.Products.SingleAsync(p => p.Id == productId);
        product.Deactivate();
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Resolves a location through the bus of the host whose gateway the product's server resolves to.</summary>
    /// <param name="host">The host.</param>
    /// <param name="productId">The product.</param>
    /// <param name="locationId">The location chosen, or null for none.</param>
    /// <param name="mode">Who the location is resolved for.</param>
    /// <returns>The resolution.</returns>
    private static async Task<Result<string?>> ResolveAsync(
        VirtualServerHost host, int productId, string? locationId, LocationResolutionMode mode)
    {
        using var scope = host.Web.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Result<string?>>(new ResolveOrderLocationQuery(productId, locationId, mode));
    }

    /// <summary>Gives a client an ordered service of the product, placed in the given location.</summary>
    /// <param name="clientId">The owner.</param>
    /// <param name="productId">The product.</param>
    /// <param name="locationId">The location the service carries.</param>
    /// <returns>The service's id.</returns>
    private async Task<int> SeedServiceAsync(int clientId, int productId, string locationId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var service = ClientService.CreateOrdered(
            clientId, productId, BillingCycle.Monthly, null, 10m, 10m, null, null, TestMoments.Seeded, locationId: locationId);
        context.ClientServices.Add(service);
        await context.SaveChangesAsync(CancellationToken.None);
        return service.Id;
    }

    /// <summary>
    /// Seeds an active virtual server product on the given plan, priced in USD, whose server group holds one server of the fake virtual
    /// server module resolving to the host's gateway, allowing the given locations.
    /// </summary>
    /// <param name="host">The host whose gateway the server resolves to.</param>
    /// <param name="plan">The product's plan.</param>
    /// <param name="locationIds">The locations the product allows.</param>
    /// <returns>The product's id.</returns>
    private async Task<int> SeedVpsProductAsync(VirtualServerHost host, string plan, params string[] locationIds)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var serverGroup = ServerGroup.Create($"vps-grp-{Guid.NewGuid():N}", ServerFillType.LeastFull);
        context.ServerGroups.Add(serverGroup);
        var productGroup = ProductGroup.Create($"vps-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(productGroup);
        await context.SaveChangesAsync(CancellationToken.None);

        var server = await ServersTestSeeds.AddServerAsync(
            context, $"vps-{Guid.NewGuid():N}", "vps.example.test", FakeVirtualServerModules.Plain);
        server.AssignToGroup(serverGroup.Id);
        FakeVirtualServerGatewayFactory.Register(server.Name, host.Gateway);

        var product = Product.Create(
            productGroup.Id, "VPS", null, null, null, plan, ProductType.Vps, 0m, 0m, TestMoments.Seeded, serverGroupId: serverGroup.Id);
        product.SetPrice("USD", BillingCycle.Monthly, 10m);
        product.SetLocations(locationIds);
        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);
        return product.Id;
    }

    /// <summary>Places a guest order for one monthly line of the product, choosing the given location.</summary>
    /// <param name="host">The host to order through.</param>
    /// <param name="productId">The product.</param>
    /// <param name="locationId">The location chosen, or null for none.</param>
    /// <returns>The response.</returns>
    private static Task<HttpResponseMessage> PlaceAsync(VirtualServerHost host, int productId, string? locationId) =>
        host.Web.CreateClient().PostAsJsonAsync("/api/orders", new
        {
            firstName = "Ada",
            lastName = "Lovelace",
            email = $"guest-{Guid.NewGuid():N}@example.test",
            password = TestPassword,
            paymentMethod = "bank_transfer",
            items = new[] { new { productId, billingCycle = nameof(BillingCycle.Monthly), locationId } },
        });

    /// <summary>Reads the location the single line of a placed order kept.</summary>
    /// <param name="response">The checkout's answer.</param>
    /// <returns>The line's location id.</returns>
    private async Task<string?> StoredLocationAsync(HttpResponseMessage response)
    {
        var orderId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderId").GetInt32();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var order = await context.Orders.AsNoTracking().Include(o => o.Items).SingleAsync(o => o.Id == orderId);
        return order.Items.Single().LocationId;
    }

    /// <summary>The location ids a product answers.</summary>
    /// <param name="product">The product as the API answers it.</param>
    /// <returns>The ids, in order.</returns>
    private static IEnumerable<string?> Ids(JsonElement product) =>
        product.GetProperty("locationIds").EnumerateArray().Select(i => i.GetString());

    /// <summary>The body of an update that keeps the seeded name and prices, and sends the locations when given.</summary>
    /// <param name="locationIds">The locations to send, or null to leave them out.</param>
    /// <returns>The body the endpoint binds.</returns>
    private static Dictionary<string, object?> UpdateBody(string[]? locationIds)
    {
        var body = new Dictionary<string, object?> { ["name"] = "Featured", ["monthlyPrice"] = 1m, ["annualPrice"] = 10m };
        if (locationIds is not null)
        {
            body["locationIds"] = locationIds;
        }

        return body;
    }
}
