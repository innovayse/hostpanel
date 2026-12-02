using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Products;

/// <summary>
/// The image a virtual server product is created from and the images a client may rebuild it from, through <c>POST /api/products</c> and
/// <c>PUT /api/products/{id}</c>: stored and read back, a product that names none (every product made before the columns existed), an
/// update that leaves them out keeping them, an empty value clearing them, and the refusals.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ProductVirtualServerImagesTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A product that names no image has none, and every platform image may be rebuilt from: what an old row reads as.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Product_NamingNoImage_HasNoneAndIsUnrestrictedAsync()
    {
        var client = await ProductsTestSeeds.AdminClientAsync(factory);
        var id = await ProductsTestSeeds.CreateProductAsync(client);

        var product = await ProductsTestSeeds.GetProductAsync(client, id);

        product.GetProperty("imageId").ValueKind.Should().Be(JsonValueKind.Null);
        product.GetProperty("rebuildImageIds").GetArrayLength().Should().Be(0);
    }

    /// <summary>The image and the rebuild images sent on create are stored and returned as they were written, a repeat and a blank dropped.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateProduct_StoresTheImageAndTheRebuildImagesAsync()
    {
        var client = await ProductsTestSeeds.AdminClientAsync(factory);
        var groupId = await ProductsTestSeeds.CreateGroupAsync(client);

        var created = await client.PostAsJsonAsync("/api/products", new
        {
            groupId,
            name = "VPS small",
            type = ProductType.Vps,
            packageName = "Small",
            monthlyPrice = 5m,
            annualPrice = 50m,
            imageId = "img-ubuntu",
            rebuildImageIds = new[] { "img-ubuntu", "img-debian", "img-ubuntu", " " },
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var product = await ProductsTestSeeds.GetProductAsync(client, await created.Content.ReadFromJsonAsync<int>());
        product.GetProperty("packageName").GetString().Should().Be("Small");
        product.GetProperty("imageId").GetString().Should().Be("img-ubuntu");
        product.GetProperty("rebuildImageIds").EnumerateArray().Select(i => i.GetString()).Should().Equal("img-ubuntu", "img-debian");
    }

    /// <summary>An update that leaves the images out keeps them, a new list replaces them, and an empty id and an empty list clear them.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task UpdateProduct_KeepsReplacesAndClearsTheImagesAsync()
    {
        var client = await ProductsTestSeeds.AdminClientAsync(factory);
        var id = await ProductsTestSeeds.CreateProductAsync(client, ProductType.Vps);
        (await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(new { imageId = "img-ubuntu", rebuildImageIds = new[] { "img-ubuntu" } })))
            .EnsureSuccessStatusCode();

        (await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(new { }))).EnsureSuccessStatusCode();
        var kept = await ProductsTestSeeds.GetProductAsync(client, id);
        (await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(new { imageId = "img-debian", rebuildImageIds = new[] { "img-debian", "img-ubuntu" } })))
            .EnsureSuccessStatusCode();
        var replaced = await ProductsTestSeeds.GetProductAsync(client, id);
        (await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(new { imageId = string.Empty, rebuildImageIds = Array.Empty<string>() })))
            .EnsureSuccessStatusCode();
        var cleared = await ProductsTestSeeds.GetProductAsync(client, id);

        kept.GetProperty("imageId").GetString().Should().Be("img-ubuntu");
        kept.GetProperty("rebuildImageIds").EnumerateArray().Select(i => i.GetString()).Should().Equal("img-ubuntu");
        replaced.GetProperty("imageId").GetString().Should().Be("img-debian");
        replaced.GetProperty("rebuildImageIds").EnumerateArray().Select(i => i.GetString()).Should().Equal("img-debian", "img-ubuntu");
        cleared.GetProperty("imageId").ValueKind.Should().Be(JsonValueKind.Null);
        cleared.GetProperty("rebuildImageIds").GetArrayLength().Should().Be(0);
    }

    /// <summary>An image id or a list longer than a product keeps is refused as a field error, and nothing is stored.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Product_ImagesBeyondTheLimits_AreRefusedAsync()
    {
        var client = await ProductsTestSeeds.AdminClientAsync(factory);
        var id = await ProductsTestSeeds.CreateProductAsync(client, ProductType.Vps);

        var longId = await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(new { imageId = new string('x', 201) }));
        var longEntry = await client.PutAsJsonAsync($"/api/products/{id}", UpdateBody(new { rebuildImageIds = new[] { new string('x', 201) } }));
        var tooMany = await client.PutAsJsonAsync(
            $"/api/products/{id}", UpdateBody(new { rebuildImageIds = Enumerable.Range(0, 101).Select(i => $"img-{i}").ToArray() }));

        await ProductsTestSeeds.AssertFieldRefusedAsync(longId, "imageId");
        await ProductsTestSeeds.AssertFieldRefusedAsync(longEntry, "rebuildImageIds");
        await ProductsTestSeeds.AssertFieldRefusedAsync(tooMany, "rebuildImageIds");
        (await ProductsTestSeeds.GetProductAsync(client, id)).GetProperty("imageId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>A domain product has nothing provisioned on it, so an image on it is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task DomainProduct_WithAnImage_IsRefusedAsync()
    {
        await using var isolated = new IntegrationTestFactory();
        await isolated.InitializeAsync();
        var client = await ProductsTestSeeds.AdminClientAsync(isolated);
        var groupId = await ProductsTestSeeds.CreateGroupAsync(client);

        var response = await client.PostAsJsonAsync("/api/products", new
        {
            groupId, name = "Domain", type = ProductType.Domain, monthlyPrice = 0m, annualPrice = 0m, imageId = "img-ubuntu",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await ProductsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.PRODUCT_DOMAIN_SHAPE_INVALID);
    }

    /// <summary>The body of an update that keeps the seeded name and prices and adds the given members.</summary>
    /// <param name="images">An object holding the image members to send; an empty object sends none.</param>
    /// <returns>The body the endpoint binds.</returns>
    private static Dictionary<string, object?> UpdateBody(object images)
    {
        var body = new Dictionary<string, object?> { ["name"] = "Featured", ["monthlyPrice"] = 1m, ["annualPrice"] = 10m };
        foreach (var member in images.GetType().GetProperties())
        {
            body[member.Name] = member.GetValue(images);
        }

        return body;
    }
}
