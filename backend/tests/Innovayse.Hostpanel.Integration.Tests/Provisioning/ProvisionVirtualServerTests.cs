using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>POST api/provisioning/{id}/provision</c> for a product on a virtual server platform: the server is created from the plan the
/// product stores as its package and the image the product names, which the admin chose from the platform's own lists on the product
/// form. A product that names no image, like every product made before images were chosen, still provisions, with the no-image marker.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ProvisionVirtualServerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The platform is asked to create the server from the product's plan and the product's image, named after the service's domain.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_UsesTheImageTheProductNamesAsync()
    {
        var gateway = new FakeVirtualServerGateway();

        var serviceId = await ProvisionAsync(gateway, "prov-vps-image", imageId: "img-debian");

        var order = gateway.Received.OfType<VirtualServerProvisionOrder>().Should().ContainSingle().Which;
        order.ServiceId.Should().Be(serviceId);
        order.Plan.Should().Be("Small");
        order.ImageId.Should().Be("img-debian");
        order.Name.Should().Be($"vps{serviceId}.example.com");
    }

    /// <summary>A product that names no image provisions with the no-image marker, so the platform answers whether it can create one without.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_ProductWithoutAnImage_SendsTheNoImageMarkerAsync()
    {
        var gateway = new FakeVirtualServerGateway();

        await ProvisionAsync(gateway, "prov-vps-noimage", imageId: null);

        gateway.Received.OfType<VirtualServerProvisionOrder>().Should().ContainSingle().Which.ImageId.Should().Be(VirtualServerProvisionOrder.NoImage);
    }

    /// <summary>
    /// Seeds a virtual server platform server in a server group, a virtual server product with a plan and an optional image, and a
    /// pending service of a client, then provisions the service as an admin.
    /// </summary>
    /// <param name="gateway">The gateway the platform's server resolves to.</param>
    /// <param name="label">A label folded into the names, for readable failures.</param>
    /// <param name="imageId">The image the product names, or <see langword="null"/> for none.</param>
    /// <returns>The id of the service that was provisioned.</returns>
    private async Task<int> ProvisionAsync(FakeVirtualServerGateway gateway, string label, string? imageId)
    {
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var http = host.Web.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.GetAdminTokenAsync());

        int serverId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var server = await ServersTestSeeds.AddServerAsync(context, $"{label}-{Guid.NewGuid():N}", "vps.example.test", FakeVirtualServerModules.Plain);
            FakeVirtualServerGatewayFactory.Register(server.Name, gateway);
            serverId = server.Id;
        }

        var serverGroupId = await ServersTestSeeds.CreateServerGroupAsync(http, $"{label}-group-{Guid.NewGuid():N}", serverId);
        var productGroupId = await ProductsTestSeeds.CreateGroupAsync(http);
        var created = await http.PostAsJsonAsync("/api/products", new
        {
            groupId = productGroupId,
            name = $"{label}-plan",
            type = ProductType.Vps,
            packageName = "Small",
            serverGroupId,
            imageId,
            monthlyPrice = 5m,
            annualPrice = 50m,
        });
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var productId = await created.Content.ReadFromJsonAsync<int>();

        var owner = await DomainsTestSeeds.RegisterOwnerAsync(factory, label);
        int serviceId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var service = ClientService.Create(owner.ClientId, productId, BillingCycle.Monthly, TestMoments.Seeded);
            context.ClientServices.Add(service);
            await context.SaveChangesAsync(CancellationToken.None);
            service.AssignHostingAccount($"vps{service.Id}.example.com", $"vps{service.Id}", "Passw0rd!");
            await context.SaveChangesAsync(CancellationToken.None);
            serviceId = service.Id;
        }

        var response = await http.PostAsync($"/api/provisioning/{serviceId}/provision", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await db.ClientServices.AsNoTracking().SingleAsync(s => s.Id == serviceId)).ServerId.Should().Be(serverId);
        return serviceId;
    }
}
