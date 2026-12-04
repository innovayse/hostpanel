using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Servers.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Services;

/// <summary>
/// A virtual server whose platform creates servers only with an SSH public key. A product on such a platform asks for a key
/// (<c>GET /api/public/products/{id}/order-requirements</c>), a trial and a direct order are refused without a valid one and keep its
/// canonical form with it, provisioning sends the key and, when the platform answers that the server has no root password, stores
/// none, and the client is offered no root password for it.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ServiceSshKeyFlowsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A real ED25519 public key, as a person pastes it with a comment.</summary>
    private const string PastedKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIG6EJIHRxsxge2aZnl+clPBfoX0nmvD7FfHXM2QQ3+3b user@host";

    /// <summary>The same key without the comment, which is what the host keeps.</summary>
    private const string CanonicalKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIG6EJIHRxsxge2aZnl+clPBfoX0nmvD7FfHXM2QQ3+3b";

    /// <summary>The order screen learns that a product on a key-requiring platform needs a key, and that any other does not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task OrderRequirements_FollowThePlatformsCapabilityAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var needsKey = await SeedVpsProductAsync(host, FakeVirtualServerModules.SshKeyRequired);
        var plain = await SeedVpsProductAsync(host, FakeVirtualServerModules.Plain);
        var http = host.Web.CreateClient();

        var keyed = await http.GetFromJsonAsync<JsonElement>($"/api/public/products/{needsKey}/order-requirements");
        var other = await http.GetFromJsonAsync<JsonElement>($"/api/public/products/{plain}/order-requirements");

        keyed.GetProperty("sshKeyRequired").GetBoolean().Should().BeTrue();
        other.GetProperty("sshKeyRequired").GetBoolean().Should().BeFalse();
    }

    /// <summary>A trial of a product whose platform needs a key is refused without one and creates nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Trial_WithoutAKey_IsRefusedAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, FakeVirtualServerModules.SshKeyRequired);
        var client = await ClientOfAsync(host, "trial-nokey");

        var response = await client.PostAsJsonAsync("/api/me/services/trial", new { productId });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED);
    }

    /// <summary>A direct order is refused without a key, with a blank one, and with something that is not a public key (a private key above all).</summary>
    /// <param name="key">What the client sent as the key.</param>
    /// <param name="code">The code the order is refused with.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null, HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED)]
    [InlineData("   ", HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED)]
    [InlineData("ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAABAQ user", HostpanelErrorCodes.PRODUCT_SSH_KEY_INVALID)]
    [InlineData("-----BEGIN OPENSSH PRIVATE KEY-----\nb3BlbnNzaC1rZXktdjEAAAAA\n-----END OPENSSH PRIVATE KEY-----", HostpanelErrorCodes.PRODUCT_SSH_KEY_INVALID)]
    public async Task Order_WithoutAValidKey_IsRefusedAsync(string? key, string code)
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, FakeVirtualServerModules.SshKeyRequired);
        var client = await ClientOfAsync(host, "order-badkey");

        var response = await client.PostAsJsonAsync(
            "/api/me/services", new { productId, billingCycle = nameof(BillingCycle.Monthly), sshPublicKey = key });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await OrdersTestSeeds.AssertCodeAsync(response, code);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("PRIVATE KEY", "a refused key is never echoed back");
    }

    /// <summary>An order with a valid key keeps its canonical form, without the comment, on the service.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Order_WithAKey_KeepsItsCanonicalFormAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, FakeVirtualServerModules.SshKeyRequired);
        var client = await ClientOfAsync(host, "order-key");

        var response = await client.PostAsJsonAsync(
            "/api/me/services", new { productId, billingCycle = nameof(BillingCycle.Monthly), sshPublicKey = PastedKey });

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var service = await StoredServiceAsync(await response.Content.ReadFromJsonAsync<int>());
        service.SshPublicKey.Should().Be(CanonicalKey);
        service.SshKeyOnly.Should().BeFalse("only the platform's answer at create time says the server has no root password");
    }

    /// <summary>A product whose platform does not need a key is ordered without one, as before.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Order_OnAPlatformWithoutTheCapability_NeedsNoKeyAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var productId = await SeedVpsProductAsync(host, FakeVirtualServerModules.Plain);
        var client = await ClientOfAsync(host, "order-nokey-ok");

        var response = await client.PostAsJsonAsync("/api/me/services", new { productId, billingCycle = nameof(BillingCycle.Monthly) });

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await StoredServiceAsync(await response.Content.ReadFromJsonAsync<int>())).SshPublicKey.Should().BeNull();
    }

    /// <summary>
    /// A create answered "no root password" stores none: the key is sent to the platform, the service is marked key-only, the password
    /// saved before the call is dropped, the staff read shows none and the client is offered no root password reset.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_SshKeyOnly_StoresNoPasswordAndOffersNoResetAsync()
    {
        var gateway = new FakeVirtualServerGateway
        {
            ProvisionAnswer = ProvisioningResult.Created("vm-keyonly") with { SshKeyOnly = true },
        };
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var productId = await SeedVpsProductAsync(host, FakeVirtualServerModules.SshKeyRequired);
        var client = await ClientOfAsync(host, "provision-keyonly");
        var ordered = await client.PostAsJsonAsync(
            "/api/me/services", new { productId, billingCycle = nameof(BillingCycle.Monthly), sshPublicKey = PastedKey });
        ordered.StatusCode.Should().Be(HttpStatusCode.Created, await ordered.Content.ReadAsStringAsync());
        var serviceId = await ordered.Content.ReadFromJsonAsync<int>();
        await PrepareForProvisioningAsync(serviceId);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host.Web);

        var provisioned = await admin.PostAsync($"/api/provisioning/{serviceId}/provision", null);

        provisioned.StatusCode.Should().Be(HttpStatusCode.NoContent, await provisioned.Content.ReadAsStringAsync());
        var sent = gateway.Received.OfType<VirtualServerProvisionOrder>().Should().ContainSingle().Which;
        sent.SshPublicKey.Should().Be(CanonicalKey);
        var stored = await StoredServiceAsync(serviceId);
        stored.SshKeyOnly.Should().BeTrue();
        stored.Password.Should().BeNull();
        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/services/{serviceId}");
        detail.GetProperty("account").GetProperty("password").ValueKind.Should().Be(JsonValueKind.Null);
        detail.GetProperty("account").GetProperty("sshKeyOnly").GetBoolean().Should().BeTrue();
        var capabilities = await client.GetFromJsonAsync<JsonElement>($"/api/me/services/{serviceId}/server/capabilities");
        capabilities.GetProperty("sshKeyOnly").GetBoolean().Should().BeTrue();
        capabilities.GetProperty("actions").EnumerateArray().Select(a => a.GetString()).Should().NotContain("root-password");
        var reset = await client.PostAsync($"/api/me/services/{serviceId}/server/root-password", null);
        reset.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await OrdersTestSeeds.AssertCodeAsync(reset, HostpanelErrorCodes.SERVICE_SSH_KEY_ONLY);
        gateway.Received.OfType<ChangeAccountPasswordOrder>().Should().BeEmpty("a password that does not exist is never reset");
    }

    /// <summary>A create that answers a password keeps it on the service and marks nothing, as before.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_WithAPassword_KeepsItAsync()
    {
        var gateway = new FakeVirtualServerGateway
        {
            ProvisionAnswer = ProvisioningResult.Created("vm-withpw") with { AssignedPassword = "platform-generated-pw" },
        };
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var productId = await SeedVpsProductAsync(host, FakeVirtualServerModules.Plain);
        var client = await ClientOfAsync(host, "provision-withpw");
        var ordered = await client.PostAsJsonAsync("/api/me/services", new { productId, billingCycle = nameof(BillingCycle.Monthly) });
        var serviceId = await ordered.Content.ReadFromJsonAsync<int>();
        await PrepareForProvisioningAsync(serviceId);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host.Web);

        var provisioned = await admin.PostAsync($"/api/provisioning/{serviceId}/provision", null);

        provisioned.StatusCode.Should().Be(HttpStatusCode.NoContent, await provisioned.Content.ReadAsStringAsync());
        var stored = await StoredServiceAsync(serviceId);
        stored.SshKeyOnly.Should().BeFalse();
        stored.Password.Should().Be("platform-generated-pw");
    }

    /// <summary>
    /// Seeds an active virtual server product, in a server group whose one server is on the given module and resolves to the host's
    /// gateway, priced in USD, with a free trial.
    /// </summary>
    /// <param name="host">The host whose gateway the server resolves to.</param>
    /// <param name="module">The module of the group's server.</param>
    /// <returns>The product's id.</returns>
    private async Task<int> SeedVpsProductAsync(VirtualServerHost host, string module)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var serverGroup = ServerGroup.Create($"ssh-grp-{Guid.NewGuid():N}", ServerFillType.LeastFull);
        context.ServerGroups.Add(serverGroup);
        var productGroup = ProductGroup.Create($"ssh-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(productGroup);
        await context.SaveChangesAsync(CancellationToken.None);

        var server = await ServersTestSeeds.AddServerAsync(context, $"ssh-{Guid.NewGuid():N}", "vps.example.test", module);
        server.AssignToGroup(serverGroup.Id);
        FakeVirtualServerGatewayFactory.Register(server.Name, host.Gateway);

        var product = Product.Create(
            productGroup.Id, "VPS", null, null, null, "Small", ProductType.Vps, 0m, 0m, TestMoments.Seeded, serverGroupId: serverGroup.Id);
        product.SetPrice("USD", BillingCycle.Monthly, 10m);
        product.ConfigureTrial(new ProductTrial(true, 14, true, [3, 1], 3));
        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);
        return product.Id;
    }

    /// <summary>Gives a pending service the domain and the password a staff or setup step would give it, so the provisioning handler accepts it.</summary>
    /// <param name="serviceId">The pending service.</param>
    /// <returns>A task that completes once the service is saved.</returns>
    private async Task PrepareForProvisioningAsync(int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var service = await context.ClientServices.SingleAsync(s => s.Id == serviceId);
        service.AssignHostingAccount($"vps-{Guid.NewGuid():N}.example.test", "root", "saved-before-the-call");
        await context.SaveChangesAsync(CancellationToken.None);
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

    /// <summary>Reads a service as it is stored.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The stored service.</returns>
    private async Task<Innovayse.Hostpanel.Domain.Services.ClientService> StoredServiceAsync(int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.ClientServices.AsNoTracking().SingleAsync(s => s.Id == serviceId);
    }
}
