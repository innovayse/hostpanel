using System.Runtime.CompilerServices;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// Seeding helpers shared by every <c>Provisioning/MyServer*Tests.cs</c> class: a host whose virtual server gateways are
/// <see cref="FakeVirtualServerGateway"/> instances, and a signed-in owner with one service on a server of a fake virtual server module.
/// </summary>
public static class VirtualServerTestSeeds
{
    /// <summary>The derived host of each shared factory, built once because every derived host holds a whole application in memory.</summary>
    private static readonly ConditionalWeakTable<IntegrationTestFactory, WebApplicationFactory<Program>> Hosts = new();

    /// <summary>
    /// Gives a test the host that resolves every virtual server gateway through <see cref="FakeVirtualServerGatewayFactory"/> and serves
    /// <see cref="FakeVirtualServerModules"/> through <see cref="FakeServerModulePluginResolver"/>, with the gateway the test scripts.
    /// </summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="gateway">The gateway this test's servers resolve to.</param>
    /// <returns>The shared derived host and the gateway.</returns>
    public static VirtualServerHost Host(IntegrationTestFactory factory, FakeVirtualServerGateway gateway)
    {
        var web = Hosts.GetValue(factory, shared => shared.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IVirtualServerGatewayFactory>(new FakeVirtualServerGatewayFactory());
            services.AddSingleton<IServerModulePluginResolver>(new FakeServerModulePluginResolver());
        })));
        return new VirtualServerHost(web, gateway);
    }

    /// <summary>
    /// Registers a client and gives them one service on a server of the given module, in the given status. The client the test acts as is a
    /// client of <paramref name="host"/>, carrying the token the shared host minted for the owner.
    /// </summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="host">The derived host the client talks to.</param>
    /// <param name="label">A short label folded into the unique email, for readable test failures.</param>
    /// <param name="module">The module of the server the service is on.</param>
    /// <param name="status">The status the service is left in: Active, Suspended or Terminated.</param>
    /// <returns>The signed-in client, its id, the server and the service.</returns>
    public static async Task<VirtualServerScenario> OwnerWithServerAsync(
        IntegrationTestFactory factory,
        VirtualServerHost host,
        string label,
        string module = FakeVirtualServerModules.Plain,
        ServiceStatus status = ServiceStatus.Active)
    {
        var owner = await DomainsTestSeeds.RegisterOwnerAsync(factory, label);
        var http = host.Web.CreateClient();
        http.DefaultRequestHeaders.Authorization = owner.Client.DefaultRequestHeaders.Authorization;

        int serverId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var server = await ServersTestSeeds.AddServerAsync(context, $"vps-{Guid.NewGuid():N}", "vps.example.test", module);
            FakeVirtualServerGatewayFactory.Register(server.Name, host.Gateway);
            serverId = server.Id;
        }

        var serviceId = await SshTestSeeds.SeedServiceAsync(factory, owner.ClientId, serverId, $"vm-{Guid.NewGuid():N}");
        if (status is ServiceStatus.Suspended)
        {
            await SshTestSeeds.ChangeServiceQuietlyAsync(factory, serviceId, s => s.Suspend(TestMoments.Seeded, hostingAlreadyUpdated: true));
        }

        if (status is ServiceStatus.Terminated)
        {
            await SshTestSeeds.ChangeServiceQuietlyAsync(factory, serviceId, s => s.Terminate(TestMoments.Seeded, hostingAlreadyUpdated: true));
        }

        return new VirtualServerScenario(http, owner.ClientId, serverId, serviceId);
    }

    /// <summary>Registers a second client who owns nothing: the "somebody else" of every ownership test, a client of <paramref name="host"/>.</summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="host">The derived host the client talks to.</param>
    /// <param name="label">A short label folded into the unique email, for readable test failures.</param>
    /// <returns>An authenticated client of <paramref name="host"/>.</returns>
    public static async Task<HttpClient> StrangerAsync(IntegrationTestFactory factory, VirtualServerHost host, string label)
    {
        var stranger = await DomainsTestSeeds.RegisterStrangerAsync(factory, label);
        var http = host.Web.CreateClient();
        http.DefaultRequestHeaders.Authorization = stranger.DefaultRequestHeaders.Authorization;
        return http;
    }

    /// <summary>Restricts the images a client may rebuild the product of a seeded service from, the way an admin does on the product form.</summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="serviceId">The service whose product is restricted.</param>
    /// <param name="imageIds">The images the product allows a rebuild from.</param>
    /// <returns>A task that completes once the product is saved.</returns>
    public static async Task RestrictRebuildImagesAsync(IntegrationTestFactory factory, int serviceId, params string[] imageIds)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var productId = await context.ClientServices.AsNoTracking().Where(s => s.Id == serviceId).Select(s => s.ProductId).SingleAsync();
        var product = await context.Products.SingleAsync(p => p.Id == productId);
        product.SetImages(null, imageIds);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Lets the clients of the product of a seeded service cut the power of their server at once, the way an admin does on the product form.</summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="serviceId">The service whose product is changed.</param>
    /// <returns>A task that completes once the product is saved.</returns>
    public static async Task AllowClientForcePowerOffAsync(IntegrationTestFactory factory, int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var productId = await context.ClientServices.AsNoTracking().Where(s => s.Id == serviceId).Select(s => s.ProductId).SingleAsync();
        var product = await context.Products.SingleAsync(p => p.Id == productId);
        product.SetAllowClientForcePowerOff(true);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Reads the provisioning reference a seeded service holds, which is the reference every order to the platform must carry.</summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="serviceId">The service.</param>
    /// <returns>The reference.</returns>
    public static async Task<string> ReferenceOfAsync(IntegrationTestFactory factory, int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return (await context.ClientServices.AsNoTracking().Where(s => s.Id == serviceId).Select(s => s.ProvisioningRef).SingleAsync())!;
    }
}
