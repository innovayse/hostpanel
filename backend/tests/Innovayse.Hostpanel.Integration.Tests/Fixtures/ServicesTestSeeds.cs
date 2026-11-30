using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// Seeding and assertion helpers shared by every <c>Services/&lt;UseCase&gt;Tests.cs</c> class, so
/// each per-use-case file states only what makes it different rather than re-deriving an admin
/// token or a client/product pair.
/// </summary>
public static class ServicesTestSeeds
{
    /// <summary>Shared test password for every user this class registers.</summary>
    public const string TestPassword = "Pass@123!";

    /// <summary>An id no seeded or created service ever takes.</summary>
    public const int NoSuchServiceId = 999_999_999;

    /// <summary>A client carrying the seeded admin's bearer token.</summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <returns>An authenticated client with the Admin role.</returns>
    public static async Task<HttpClient> AdminClientAsync(IntegrationTestFactory factory)
    {
        var client = factory.CreateClient();
        var token = await factory.GetAdminTokenAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Reads the <c>type</c> field of a problem+json refusal.</summary>
    /// <param name="response">The HTTP response.</param>
    /// <returns>The error code.</returns>
    public static async Task<string?> CodeOfAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("type").GetString();
    }

    /// <summary>Seeds a client and an active hosting product, priced only in USD.</summary>
    /// <param name="scope">The DI scope to seed through.</param>
    /// <param name="monthlyPrice">The product's monthly USD price, or <see langword="null"/> for none.</param>
    /// <returns>The client id and product id.</returns>
    public static async Task<ClientProductIds> SeedClientAndProductAsync(
        IServiceScope scope, decimal? monthlyPrice)
    {
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        context.Clients.Add(client);

        var group = ProductGroup.Create($"services-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(group);
        await context.SaveChangesAsync(CancellationToken.None);

        var product = Product.Create(group.Id, "Starter", null, null, null, "starter", ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        if (monthlyPrice is { } price)
        {
            product.SetPrice("USD", BillingCycle.Monthly, price);
        }

        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);

        return new ClientProductIds(client.Id, product.Id);
    }

    /// <summary>
    /// Registers a new client user, waits for Wolverine to create the corresponding
    /// <c>Client</c> row, and returns an authenticated <see cref="HttpClient"/> alongside its
    /// numeric client id.
    /// </summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="label">A short, unique-per-test label folded into the registered email.</param>
    /// <returns>The authenticated client and its numeric client id.</returns>
    public static async Task<SignedInClient> RegisterOwnerAsync(
        IntegrationTestFactory factory, string label)
    {
        var httpClient = factory.CreateClient();
        var email = $"{label}-{Guid.NewGuid():N}@example.com";
        var registerResponse = await httpClient.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = TestPassword,
            firstName = "Service",
            lastName = "Owner"
        });
        registerResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var userId = (await registerResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetString()!;

        var token = await factory.GetClientTokenAsync(email, TestPassword);
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clientId = 0;
        for (var i = 0; i < 10 && clientId == 0; i++)
        {
            await Task.Delay(300);
            var meResponse = await httpClient.GetAsync("/api/clients/me");
            if (meResponse.IsSuccessStatusCode)
            {
                var json = await meResponse.Content.ReadFromJsonAsync<JsonElement>();
                if (json.TryGetProperty("id", out var idProp))
                {
                    clientId = idProp.GetInt32();
                }
            }
        }

        clientId.Should().BeGreaterThan(0, "Wolverine should have created the Client record");
        return new SignedInClient(httpClient, clientId, userId, email);
    }

    /// <summary>
    /// Registers a second client user who owns nothing: the "somebody else" of every ownership
    /// test. It waits for the stranger's own <c>Client</c> row, which Wolverine creates after
    /// registration: until that row exists, a route behind <c>RequiresClientPermission</c> answers
    /// 403 <c>CLIENT_PERMISSION_DENIED</c> instead of the 404 an ownership test expects.
    /// </summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <returns>An authenticated client for the stranger.</returns>
    public static async Task<HttpClient> RegisterStrangerAsync(IntegrationTestFactory factory)
    {
        var httpClient = factory.CreateClient();
        var email = $"my-service-stranger-{Guid.NewGuid():N}@example.com";
        var registerResponse = await httpClient.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = TestPassword,
            firstName = "Service",
            lastName = "Stranger"
        });
        registerResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var token = await factory.GetClientTokenAsync(email, TestPassword);
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await DomainsTestSeeds.WaitForClientIdAsync(httpClient);
        return httpClient;
    }

    /// <summary>Creates a Pending service directly against the database, owned by the given client.</summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="clientId">The owning client's primary key.</param>
    /// <param name="domain">The domain the service carries, or <see langword="null"/> for none.</param>
    /// <param name="productType">The type of the product the service orders; a hosting product unless a test needs another.</param>
    /// <param name="sku">The SKU the ordered product carries, or <see langword="null"/> for none.</param>
    /// <returns>The new service's primary key.</returns>
    public static async Task<int> SeedPendingServiceAsync(
        IntegrationTestFactory factory, int clientId, string? domain = null, ProductType productType = ProductType.SharedHosting, string? sku = null)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        // The client row already exists (created by Wolverine on registration); only the
        // product and the service are seeded here.
        var group = ProductGroup.Create($"my-services-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(group);
        await context.SaveChangesAsync(CancellationToken.None);

        var product = Product.Create(group.Id, "Starter", null, null, null, "starter", productType, 2m, 20m, TestMoments.Seeded);
        product.SetSku(sku);
        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);

        var service = domain is null
            ? Domain.Services.ClientService.Create(clientId, product.Id, BillingCycle.Monthly, TestMoments.Seeded)
            : Domain.Services.ClientService.CreateOrdered(
                clientId, product.Id, BillingCycle.Monthly, domain, 0m, 0m, null, null, TestMoments.Seeded);
        context.ClientServices.Add(service);
        await context.SaveChangesAsync(CancellationToken.None);

        return service.Id;
    }

    /// <summary>
    /// Seeds cancellation requests of one service straight into the database, each created a minute after the one given
    /// before it, so the first given is the oldest.
    /// </summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="serviceId">The service the requests are about.</param>
    /// <param name="requests">The type, the reason and whether it is closed, for each request.</param>
    /// <returns>The primary keys of the new requests, in the order given.</returns>
    public static async Task<List<int>> SeedCancellationRequestsAsync(
        IntegrationTestFactory factory, int serviceId, IReadOnlyList<(CancellationType Type, string? Reason, bool Closed)> requests)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var created = new List<Domain.Services.CancellationRequest>();
        var moment = TestMoments.Seeded.AddHours(-1);
        foreach (var (type, reason, closed) in requests)
        {
            var request = Domain.Services.CancellationRequest.Create(serviceId, type, reason);
            request.Backdate(moment);
            moment = moment.AddMinutes(1);
            if (closed)
            {
                request.Close();
            }

            created.Add(request);
        }

        context.CancellationRequests.AddRange(created);
        await context.SaveChangesAsync(CancellationToken.None);
        return created.Select(r => r.Id).ToList();
    }

    /// <summary>
    /// Seeds a client, a product and one service of theirs in the given status. The transitions are
    /// recorded as already done on the hosting panel, so no panel call is asked for.
    /// </summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <param name="status">The status the service is left in.</param>
    /// <returns>The new service's primary key.</returns>
    public static async Task<int> SeedServiceAsync(IntegrationTestFactory factory, ServiceStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var (clientId, productId) = await SeedClientAndProductAsync(scope, monthlyPrice: 1m);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var service = Domain.Services.ClientService.Create(clientId, productId, BillingCycle.Monthly, TestMoments.Seeded);
        if (status is ServiceStatus.Pending)
        {
            context.ClientServices.Add(service);
        }
        else
        {
            await AddActivatedAsync(context, service, "acct1", TestMoments.Seeded);
        }

        if (status is ServiceStatus.Suspended)
        {
            service.Suspend(TestMoments.Seeded, hostingAlreadyUpdated: true);
        }

        if (status is ServiceStatus.Terminated)
        {
            service.Terminate(TestMoments.Seeded, hostingAlreadyUpdated: true);
        }

        await context.SaveChangesAsync(CancellationToken.None);

        return service.Id;
    }

    /// <summary>
    /// Adds a new service, saves it, then activates it, the order provisioning follows: the
    /// activation's event names the service by its id, which only a saved service has. The
    /// activation itself is left unsaved, so the caller can change more on the service and save once.
    /// </summary>
    /// <param name="context">The data context to seed through; the service stays tracked by it.</param>
    /// <param name="service">The new, pending service.</param>
    /// <param name="provisioningRef">The hosting panel's reference for the account.</param>
    /// <param name="activatedAt">When the service went live, also the start of its first billing period.</param>
    /// <param name="serverId">The server the account lives on, or <see langword="null"/> when none is recorded.</param>
    /// <returns>A task that completes once the service is saved and activated.</returns>
    public static async Task AddActivatedAsync(
        IHostpanelDbContext context,
        Domain.Services.ClientService service,
        string provisioningRef,
        DateTimeOffset activatedAt,
        int? serverId = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(service);

        context.ClientServices.Add(service);
        await context.SaveChangesAsync(CancellationToken.None);

        if (serverId is { } server)
        {
            service.ActivateOn(server, provisioningRef, activatedAt, activatedAt);
        }
        else
        {
            service.Activate(provisioningRef, activatedAt, activatedAt);
        }
    }

    /// <summary>Adds a service on a server, active with the given cycle and recurring amount, optionally suspended afterwards; the caller saves.</summary>
    /// <param name="context">The data context to seed through.</param>
    /// <param name="clientId">The owning client.</param>
    /// <param name="productId">The ordered product.</param>
    /// <param name="serverId">The server the service runs on.</param>
    /// <param name="cycle">The billing cycle.</param>
    /// <param name="recurring">The recurring amount.</param>
    /// <param name="suspend">Whether to suspend the service after activating it.</param>
    /// <returns>A task that completes once the service is added.</returns>
    public static async Task AddActiveServiceOnServerAsync(
        IHostpanelDbContext context, int clientId, int productId, int serverId, BillingCycle cycle, decimal recurring, bool suspend)
    {
        var service = Domain.Services.ClientService.Create(clientId, productId, cycle, TestMoments.Seeded);
        await AddActivatedAsync(context, service, "provisioning-ref", TestMoments.Seeded, serverId);
        service.ChangeBillingTerms(new Domain.Services.ServiceBillingTerms(cycle, 1, 0m, recurring, null, null, null, null));
        if (suspend)
        {
            service.Suspend(TestMoments.Seeded, "non-payment", hostingAlreadyUpdated: true);
        }
    }

    /// <summary>
    /// Seeds four services of one client that differ in status, product, billing cycle and domain: a pending one, an
    /// active one, a suspended one that runs on a linked registered domain and a terminated one, created a minute apart.
    /// </summary>
    /// <param name="factory">The shared API + PostgreSQL host.</param>
    /// <returns>The mix, with the services created pending, active, suspended, terminated in that order.</returns>
    public static async Task<ServiceListMix> SeedServiceMixAsync(IntegrationTestFactory factory)
    {
        var token = Guid.NewGuid().ToString("N")[..10];
        using var scope = factory.Services.CreateScope();
        var (clientId, _) = await SeedClientAndProductAsync(scope, monthlyPrice: 1m);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var group = ProductGroup.Create($"service-mix-{token}", null);
        context.ProductGroups.Add(group);
        await context.SaveChangesAsync(CancellationToken.None);

        var alpha = Product.Create(group.Id, $"Alpha-{token}", null, null, null, $"alpha-{token}", ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        var beta = Product.Create(group.Id, $"Beta-{token}", null, null, null, $"beta-{token}", ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        context.Products.AddRange(alpha, beta);
        await context.SaveChangesAsync(CancellationToken.None);

        var pending = Domain.Services.ClientService.CreateOrdered(
            clientId, alpha.Id, BillingCycle.Monthly, $"pending-{token}.example", 0m, 0m, null, null, TestMoments.Seeded.AddMinutes(1));
        context.ClientServices.Add(pending);
        await context.SaveChangesAsync(CancellationToken.None);

        var active = Domain.Services.ClientService.CreateOrdered(
            clientId, alpha.Id, BillingCycle.Annual, $"active-{token}.example", 0m, 0m, null, null, TestMoments.Seeded.AddMinutes(2));
        await AddActivatedAsync(context, active, "mix-active", TestMoments.Seeded.AddMinutes(2));

        var suspended = Domain.Services.ClientService.Create(clientId, beta.Id, BillingCycle.Monthly, TestMoments.Seeded.AddMinutes(3));
        await AddActivatedAsync(context, suspended, "mix-suspended", TestMoments.Seeded.AddMinutes(3));
        suspended.Suspend(TestMoments.Seeded.AddMinutes(4), hostingAlreadyUpdated: true);

        var terminated = Domain.Services.ClientService.CreateOrdered(
            clientId, beta.Id, BillingCycle.Quarterly, $"gone-{token}.example", 0m, 0m, null, null, TestMoments.Seeded.AddMinutes(5));
        await AddActivatedAsync(context, terminated, "mix-terminated", TestMoments.Seeded.AddMinutes(5));
        terminated.Terminate(TestMoments.Seeded.AddMinutes(6), hostingAlreadyUpdated: true);
        await context.SaveChangesAsync(CancellationToken.None);

        // The suspended service shows the registered domain linked to it, the way a service ordered with a domain does.
        var linked = RegisteredDomain.Import(
            clientId, $"linked-{token}.com", DomainStatus.Active, TestMoments.Seeded, TestMoments.Seeded.AddYears(1),
            autoRenew: false, TestCurrencies.Base, registrar: null, registrarModule: null);
        linked.LinkService(suspended.Id);
        context.Domains.Add(linked);
        await context.SaveChangesAsync(CancellationToken.None);

        return new ServiceListMix(token, clientId, alpha.Id, beta.Id, pending.Id, active.Id, suspended.Id, terminated.Id);
    }

    /// <summary>Reads one page of the admin service list.</summary>
    /// <param name="admin">A client authenticated as Admin.</param>
    /// <param name="queryString">The query string, without the leading question mark.</param>
    /// <returns>The ids of the page in the order the list gave them, and the total count of matches.</returns>
    public static async Task<(List<int> Ids, int TotalCount)> ListServiceIdsAsync(HttpClient admin, string queryString)
    {
        var response = await admin.GetAsync($"/api/services?{queryString}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var ids = body.RootElement.GetProperty("items").EnumerateArray().Select(s => s.GetProperty("id").GetInt32()).ToList();
        return (ids, body.RootElement.GetProperty("totalCount").GetInt32());
    }

    /// <summary>Reads the sentences a refusal reports for one field of the request.</summary>
    /// <param name="response">The 400 response.</param>
    /// <param name="field">The field's name; the letter case does not matter.</param>
    /// <returns>The field's sentences, empty when the refusal names no such field.</returns>
    public static async Task<List<string>> FieldMessagesAsync(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!body.RootElement.TryGetProperty("errors", out var errors))
        {
            return [];
        }

        return errors.EnumerateObject()
            .Where(e => string.Equals(e.Name, field, StringComparison.OrdinalIgnoreCase))
            .SelectMany(e => e.Value.EnumerateArray().Select(m => m.GetString()!))
            .ToList();
    }
}
