using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Fraud.Enums;
using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// Seeding and authentication helpers shared by every Orders use-case test file, so the seeding
/// logic exists exactly once rather than once per use case.
/// </summary>
public static class OrdersTestSeeds
{
    /// <summary>Shared test password for every seeded test user.</summary>
    public const string TestPassword = "Pass@123!";

    /// <summary>Builds a client carrying the seeded admin's bearer token.</summary>
    /// <param name="factory">The factory whose admin credentials to mint a token from.</param>
    /// <returns>An authenticated admin <see cref="HttpClient"/>.</returns>
    public static async Task<HttpClient> AdminClientAsync(IntegrationTestFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await factory.GetAdminTokenAsync());
        return client;
    }

    /// <summary>
    /// Registers a client user over HTTP and authenticates a client carrying their bearer token:
    /// the "wrong role" caller of an admin-only order action.
    /// </summary>
    /// <param name="factory">The factory to mint a client token from.</param>
    /// <returns>An authenticated, non-staff <see cref="HttpClient"/>.</returns>
    public static async Task<HttpClient> ClientCallerAsync(IntegrationTestFactory factory)
    {
        var email = $"orders-{Guid.NewGuid():N}@example.test";
        var httpClient = factory.CreateClient();
        var registered = await httpClient.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = TestPassword,
            firstName = "Orders",
            lastName = "Caller",
        });
        registered.EnsureSuccessStatusCode();

        httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await factory.GetClientTokenAsync(email, TestPassword));
        return httpClient;
    }

    /// <summary>Seeds a client and an active hosting product, and a pending order for them with one plain line.</summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <param name="status">The status to leave the seeded order in.</param>
    /// <returns>The new order's primary key.</returns>
    public static async Task<int> SeedOrderAsync(IntegrationTestFactory factory, OrderStatus status = OrderStatus.Pending)
    {
        var ids = await SeedOrdersAsync(factory, [($"ORD-{Guid.NewGuid():N}"[..12], status)]);
        return ids.Single();
    }

    /// <summary>
    /// Seeds one client and one hosting product, and an order for them with one plain line per entry, saved one after the
    /// other so a later entry is the newer order.
    /// </summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <param name="orders">The number and the status to leave each order in.</param>
    /// <returns>The primary keys of the new orders, in the order given.</returns>
    public static async Task<List<int>> SeedOrdersAsync(
        IntegrationTestFactory factory, IReadOnlyList<(string OrderNumber, OrderStatus Status)> orders)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        db.Clients.Add(client);

        var group = ProductGroup.Create($"orders-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync();

        var product = Product.Create(
            group.Id, "Starter Hosting", null, null, null, null, ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var ids = new List<int>();
        foreach (var (orderNumber, status) in orders)
        {
            var order = Order.Create(orderNumber, client.Id, "bank_transfer", ipAddress: null, currency: "USD", now: TestMoments.Seeded);
            order.AddItem(product.Id, "Starter Hosting", BillingCycle.Monthly, 10m, 10m, domain: null, hostname: null);

            if (status == OrderStatus.Cancelled)
            {
                order.Cancel();
            }
            else if (status == OrderStatus.Active)
            {
                order.Accept(TestMoments.Seeded);
            }
            else if (status == OrderStatus.UnderReview)
            {
                order.HoldForReview(60, [FraudReasonCode.DisposableEmail]);
            }

            db.Orders.Add(order);
            await db.SaveChangesAsync();
            ids.Add(order.Id);
        }

        return ids;
    }

    /// <summary>Seeds four orders of one client that differ in number and status, for the order list tests.</summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <returns>The mix, with alpha, beta, gamma and delta placed in that order, so delta is the newest.</returns>
    public static async Task<OrderListMix> SeedOrderMixAsync(IntegrationTestFactory factory)
    {
        var token = Guid.NewGuid().ToString("N")[..8];
        var ids = await SeedOrdersAsync(
            factory,
            [
                ($"{token}-ALPHA", OrderStatus.Pending),
                ($"{token}-BETA", OrderStatus.Cancelled),
                ($"{token}-GAMMA", OrderStatus.Active),
                ($"{token}-DELTA", OrderStatus.Pending),
            ]);
        return new OrderListMix(token, ids[0], ids[1], ids[2], ids[3]);
    }

    /// <summary>Reads one page of the order list.</summary>
    /// <param name="admin">A client authenticated as Admin.</param>
    /// <param name="url">The list address with its query string.</param>
    /// <returns>The ids of the page in the order the list gave them, and the total count of matches.</returns>
    public static async Task<(List<int> Ids, int TotalCount)> ListOrderIdsAsync(HttpClient admin, string url)
    {
        var response = await admin.GetAsync(url);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var ids = body.RootElement.GetProperty("items").EnumerateArray().Select(o => o.GetProperty("id").GetInt32()).ToList();
        return (ids, body.RootElement.GetProperty("totalCount").GetInt32());
    }

    /// <summary>
    /// Accepts a seeded order without running its lines, so a test can run line fulfilment itself: only an accepted order
    /// has lines to fulfil.
    /// </summary>
    /// <param name="factory">The factory whose database holds the order.</param>
    /// <param name="orderId">The pending order.</param>
    /// <returns>A task that completes when the order is Active with its lines still pending.</returns>
    public static async Task AcceptWithoutFulfilmentAsync(IntegrationTestFactory factory, int orderId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.Orders.Include(o => o.Items).FirstAsync(o => o.Id == orderId);
        order.Accept(TestMoments.Seeded);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds a client, a hosting product, and a Pending order with a registration line for a domain
    /// already registered here (so the registrar refuses it) followed by a hosting line.
    /// </summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <returns>The order, client, hosting product and refused domain.</returns>
    public static async Task<TakenDomainOrder> SeedTakenDomainAndHostingOrderAsync(IntegrationTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        db.Clients.Add(client);
        var group = ProductGroup.Create($"orders-taken-domain-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        var domainName = $"taken-{Guid.NewGuid():N}"[..18] + ".example";
        var holder = Client.Create($"subject-{Guid.NewGuid():N}", "Grace", "Hopper", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        db.Clients.Add(holder);
        await db.SaveChangesAsync();
        db.Domains.Add(RegisteredDomain.Register(
            holder.Id, domainName, TestMoments.Seeded, TestMoments.Seeded.AddYears(1), autoRenew: false, whoisPrivacy: false, priceCurrency: "USD"));
        await db.SaveChangesAsync();

        var product = Product.Create(
            group.Id, "Starter Hosting", null, null, null, null, ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..12], client.Id, "bank_transfer", ipAddress: null, currency: "USD", now: TestMoments.Seeded);
        order.AddItem(
            product.Id, domainName, BillingCycle.Annual, 10m, 10m, domain: domainName, hostname: null,
            domainAction: DomainAction.Register, years: 1);
        order.AddItem(product.Id, "Starter Hosting", BillingCycle.Monthly, 10m, 10m, domain: null, hostname: null);
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new TakenDomainOrder(order.Id, client.Id, product.Id, domainName);
    }

    /// <summary>
    /// Seeds a client and a Pending order with two registration lines, each for a domain already registered here (so the
    /// registrar refuses both).
    /// </summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <returns>The order, the client and the two refused domains.</returns>
    public static async Task<TwoTakenDomainsOrder> SeedTwoTakenDomainsOrderAsync(IntegrationTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        var holder = Client.Create($"subject-{Guid.NewGuid():N}", "Grace", "Hopper", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        db.Clients.AddRange(client, holder);
        var group = ProductGroup.Create($"orders-two-taken-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync();

        var first = $"taken-a-{Guid.NewGuid():N}"[..20] + ".example";
        var second = $"taken-b-{Guid.NewGuid():N}"[..20] + ".example";
        foreach (var name in new[] { first, second })
        {
            db.Domains.Add(RegisteredDomain.Register(
                holder.Id, name, TestMoments.Seeded, TestMoments.Seeded.AddYears(1), autoRenew: false, whoisPrivacy: false, priceCurrency: "USD"));
        }

        var product = Product.Create(
            group.Id, "Domain", null, null, null, null, ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..12], client.Id, "bank_transfer", ipAddress: null, currency: "USD", now: TestMoments.Seeded);
        foreach (var name in new[] { first, second })
        {
            order.AddItem(
                product.Id, name, BillingCycle.Annual, 10m, 10m, domain: name, hostname: null,
                domainAction: DomainAction.Register, years: 1);
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new TwoTakenDomainsOrder(order.Id, client.Id, first, second);
    }

    /// <summary>Seeds a client and a Pending order with one line for a digital product and one for a hosting product.</summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <returns>The order, client and the two products.</returns>
    public static async Task<DigitalAndHostingOrder> SeedDigitalAndHostingOrderAsync(IntegrationTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        db.Clients.Add(client);
        var group = ProductGroup.Create($"orders-digital-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync();

        var digital = Product.Create(group.Id, "Credits", null, null, null, null, ProductType.Digital, 0m, 0m, TestMoments.Seeded);
        var hosting = Product.Create(group.Id, "Starter Hosting", null, null, null, null, ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        db.Products.AddRange(digital, hosting);
        await db.SaveChangesAsync();

        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..12], client.Id, "bank_transfer", ipAddress: null, currency: "USD", now: TestMoments.Seeded);
        order.AddItem(digital.Id, "Credits", BillingCycle.Monthly, 10m, 10m, domain: null, hostname: null);
        order.AddItem(hosting.Id, "Starter Hosting", BillingCycle.Monthly, 10m, 10m, domain: null, hostname: null);
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new DigitalAndHostingOrder(order.Id, client.Id, digital.Id, hosting.Id);
    }

    /// <summary>Seeds an active hosting product priced in USD.</summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <returns>The new product's primary key.</returns>
    public static async Task<int> SeedProductAsync(IntegrationTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var group = ProductGroup.Create($"orders-product-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync();

        var product = Product.Create(
            group.Id, "Starter Hosting", null, null, null, null, ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        product.SetPrice("USD", BillingCycle.Monthly, 19.99m);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product.Id;
    }

    /// <summary>Seeds an active USD product with a cap on live services and a one-per-client rule, and switches the bank transfer on.</summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <param name="max">The cap on live services, or null for unlimited.</param>
    /// <param name="onePerClient">Whether a client may hold only one.</param>
    /// <returns>The new product's primary key.</returns>
    public static async Task<int> SeedLimitedProductAsync(IntegrationTestFactory factory, int? max, bool onePerClient)
    {
        await EnableBankTransferAsync(factory);
        var productId = await SeedProductAsync(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var product = await db.Products.FindAsync(productId);
        product!.SetMaxActiveServices(max);
        product.SetOnePerClient(onePerClient);
        await db.SaveChangesAsync();
        return productId;
    }

    /// <summary>Seeds a client, a Pending order with one line, and its linked unpaid invoice.</summary>
    /// <param name="factory">The factory whose database the pair is seeded in.</param>
    /// <param name="currency">The ISO 4217 code the order and its invoice are billed in.</param>
    /// <returns>The order id, its payment token and its linked invoice id.</returns>
    public static async Task<SeededInvoicedOrder> SeedOrderWithInvoiceAsync(
        IntegrationTestFactory factory, string currency = "USD")
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        db.Clients.Add(client);
        await db.SaveChangesAsync();

        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..12], client.Id, "bank-gateway", ipAddress: null, currency: currency, now: TestMoments.Seeded);
        order.AddItem(await DomainsTestSeeds.SeedHostingProductAsync(db), "Starter Hosting", BillingCycle.Monthly, 25m, 25m, domain: null, hostname: null);
        db.Orders.Add(order);

        var invoice = Invoice.Create(client.Id, TestMoments.Seeded.AddDays(7), currency, TestMoments.Seeded);
        invoice.AddItem("Starter Hosting", 25m, 1);
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        order.LinkInvoice(invoice.Id);
        await db.SaveChangesAsync();

        return new SeededInvoicedOrder(order.Id, order.PaymentToken, invoice.Id);
    }

    /// <summary>Seeds a client and a Pending order with one line, but no linked invoice at all.</summary>
    /// <param name="factory">The factory whose database the order is seeded in.</param>
    /// <returns>The order id and its payment token.</returns>
    public static async Task<SeededOrder> SeedUninvoicedOrderAsync(IntegrationTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        db.Clients.Add(client);
        await db.SaveChangesAsync();

        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..12], client.Id, "bank-gateway", ipAddress: null, currency: "USD", now: TestMoments.Seeded);
        order.AddItem(await DomainsTestSeeds.SeedHostingProductAsync(db), "Starter Hosting", BillingCycle.Monthly, 25m, 25m, domain: null, hostname: null);
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new SeededOrder(order.Id, order.PaymentToken);
    }

    /// <summary>Switches the bank-transfer integration on through the real admin endpoint.</summary>
    /// <param name="factory">The factory to mint an admin token from.</param>
    /// <returns>A task that completes once the switch is on.</returns>
    public static async Task EnableBankTransferAsync(IntegrationTestFactory factory)
    {
        var admin = await AdminClientAsync(factory);
        var response = await admin.PutAsJsonAsync(
            "/api/admin/integrations/bank-transfer",
            new { isEnabled = true, config = new Dictionary<string, string> { ["iban"] = BankTransferTestSeeds.Iban } });
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.NoContent);
    }

    /// <summary>Seeds a USD-sold TLD and the AMD and USD rates, so the conversion is deterministic.</summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <param name="tld">The extension, without the dot.</param>
    /// <param name="usdSellPrice">The one-year USD sell price of registration.</param>
    /// <returns>The AMD amount the stored rates convert the USD price to.</returns>
    public static async Task<decimal> SeedUsdTldAndRatesAsync(IntegrationTestFactory factory, string tld, decimal usdSellPrice)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rows = await db.Currencies.ToListAsync();
        var usd = rows.SingleOrDefault(c => c.Code == "USD");
        if (usd is null)
        {
            usd = Currency.Create("USD", "840", "$", string.Empty, 2, 1m, isBase: !rows.Any(c => c.IsBase));
            db.Currencies.Add(usd);
        }

        var amd = rows.SingleOrDefault(c => c.Code == "AMD");
        if (amd is null)
        {
            amd = Currency.Create("AMD", "051", "֏", string.Empty, 2, 0.0026m, isBase: false);
            db.Currencies.Add(amd);
        }

        var prices = new Dictionary<int, decimal> { [1] = usdSellPrice };
        var config = TldConfig.Create(tld, TestRegistrarModules.First, "USD", "USD", true, 1, ["test"]);
        config.UpdateSellPrices(prices, prices, prices);
        db.TldConfigs.Add(config);
        await db.SaveChangesAsync();

        // The pricing query keeps the enabled configs for minutes; drop them so this TLD is seen.
        scope.ServiceProvider.GetRequiredService<IMemoryCache>().Remove("tld-pricing-configs");

        return usd.ConvertTo(usdSellPrice, amd);
    }

    /// <summary>Seeds an active domain product, the line item a domain order points at.</summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <returns>The new product's primary key.</returns>
    public static async Task<int> SeedDomainProductAsync(IntegrationTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var group = ProductGroup.Create($"place-order-domain-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync();

        var product = Product.Create(
            group.Id, "Domain Registration", null, null, null, null, ProductType.Domain, 0m, 0m, TestMoments.Seeded);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product.Id;
    }

    /// <summary>Asserts the refusal carries the expected error code, which is what a client branches on.</summary>
    /// <param name="response">The refusal.</param>
    /// <param name="expected">The code it must carry.</param>
    /// <returns>A task that completes once the body has been read.</returns>
    public static async Task AssertCodeAsync(HttpResponseMessage response, string expected)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("type").GetString().Should().Be(expected);
    }

    /// <summary>
    /// Seeds, for an existing client, a pending order with one line and the invoice raised for it. The order records no payer,
    /// as one placed before payers were recorded.
    /// </summary>
    /// <param name="factory">The factory whose database to seed against.</param>
    /// <param name="clientId">The client the order and the invoice belong to.</param>
    /// <returns>The new order and invoice.</returns>
    public static async Task<SeededInvoicedOrder> SeedOrderWithInvoiceForClientAsync(IntegrationTestFactory factory, int clientId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..12], clientId, "bank_transfer", ipAddress: null, currency: "USD", now: TestMoments.Seeded);
        order.AddItem(await DomainsTestSeeds.SeedHostingProductAsync(db), "Starter Hosting", BillingCycle.Monthly, 25m, 25m, domain: null, hostname: null);
        db.Orders.Add(order);

        var invoice = Invoice.Create(clientId, TestMoments.Seeded.AddDays(7), "USD", TestMoments.Seeded);
        invoice.AddItem("Starter Hosting", 25m, 1);
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        order.LinkInvoice(invoice.Id);
        await db.SaveChangesAsync();

        return new SeededInvoicedOrder(order.Id, order.PaymentToken, invoice.Id);
    }
}
