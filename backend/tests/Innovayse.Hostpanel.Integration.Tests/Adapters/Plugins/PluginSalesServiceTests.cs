using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Plugins.Common;
using Innovayse.Hostpanel.Application.Products.Commands.UpdateProduct;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionService;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>
/// <see cref="PluginSalesService"/> against Postgres: who may call it, that a plugin reaches only the products it owns,
/// what it refuses, how an offer is retired, and the way of a bought offer from checkout to the fulfilment plugin.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PluginSalesServiceTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A saved offer is a one-off digital product under the plugin's SKU, listed back to the admin.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Save_CreatesAOneOffProductUnderThePluginsSku()
    {
        var plugin = NewSeller();

        var saved = (await SaveAsync(plugin, Spec("pack-1", 12m))).Value!;
        var listed = (await ListAsync(plugin, Admin(plugin))).Value!;

        saved.CheckoutPath.Should().Be($"/configure/{saved.ProductId}");
        listed.Should().ContainSingle().Which.Should().Be(saved);
        var product = await ProductAsync(saved.ProductId);
        product.Sku.Should().Be($"{plugin.Manifest.Id}:pack-1".ToUpperInvariant());
        product.Type.Should().Be(ProductType.Digital);
        product.IsOneTime.Should().BeTrue();
        product.OwnerPluginId.Should().Be(plugin.Manifest.Id);
    }

    /// <summary>First saves made at the same moment end up in one product group.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FirstSaves_AtTheSameMoment_ShareOneGroup()
    {
        var plugin = NewSeller();

        var saved = await Task.WhenAll(Enumerable.Range(1, 5).Select(i => SaveAsync(plugin, Spec($"pack-{i}", i))));

        saved.Should().OnlyContain(outcome => outcome.Failure == null);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.ProductGroups.CountAsync(g => g.OwnerPluginId == plugin.Manifest.Id)).Should().Be(1);
        (await db.Products.Where(p => p.OwnerPluginId == plugin.Manifest.Id).Select(p => p.GroupId).Distinct().CountAsync())
            .Should().Be(1);
    }

    /// <summary>A plugin that would never hear of a payment cannot save an offer.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Save_WithoutFulfilment_IsNotAllowed()
    {
        var outcome = await SaveAsync(NewSeller(fulfils: false), Spec("pack", 5m));

        outcome.Failure.Should().Be(PluginHostAccessFailure.NotAllowed);
    }

    /// <summary>A plugin that does not declare the access, and a client call that writes, are not allowed.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Writes_NeedTheDeclaredAccessAndAnAdminCall()
    {
        var undeclared = NewSeller(hostAccess: []);
        var plugin = NewSeller();
        var clientCall = Client(plugin, 1);

        (await SaveAsync(undeclared, Spec("pack", 1m))).Failure.Should().Be(PluginHostAccessFailure.NotAllowed);
        (await ListAsync(undeclared, Admin(undeclared))).Failure.Should().Be(PluginHostAccessFailure.NotAllowed);
        (await SaveAsync(plugin, Spec("pack", 1m), clientCall)).Failure.Should().Be(PluginHostAccessFailure.NotAllowed);
        using var scope = factory.Services.CreateScope();
        (await Service(scope, plugin).RemoveAsync(clientCall, "pack", CancellationToken.None))
            .Should().Be(PluginHostAccessFailure.NotAllowed);
    }

    /// <summary>A product that merely carries the plugin's SKU prefix is neither listed, changed nor removed.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ProductWithThePluginsSkuPrefix_IsNotThePlugins()
    {
        var plugin = NewSeller();
        var staffSku = $"{plugin.Manifest.Id}:staff";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var group = ProductGroup.Create($"sales-staff-{Guid.NewGuid():N}", null);
            db.ProductGroups.Add(group);
            await db.SaveChangesAsync(CancellationToken.None);
            var product = Product.Create(group.Id, "Staff", null, null, null, null, ProductType.Digital, 0m, 0m, TestMoments.Seeded);
            product.SetSku(staffSku);
            db.Products.Add(product);
            await db.SaveChangesAsync(CancellationToken.None);
        }

        (await SaveAsync(plugin, Spec("staff", 3m))).Failure.Should().Be(PluginHostAccessFailure.Conflict);
        (await ListAsync(plugin, Admin(plugin))).Value.Should().BeEmpty();
        using var reading = factory.Services.CreateScope();
        (await Service(reading, plugin).RemoveAsync(Admin(plugin), "staff", CancellationToken.None))
            .Should().Be(PluginHostAccessFailure.NotFound);
    }

    /// <summary>A key, name, price or metadata outside the limits is refused and writes nothing.</summary>
    /// <param name="key">The key.</param>
    /// <param name="name">The name.</param>
    /// <param name="price">The price, as invariant text.</param>
    /// <param name="metadata">The metadata.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("Upper", "Pack", "1", null)]
    [InlineData("a b", "Pack", "1", null)]
    [InlineData("a--b", "Pack", "1", null)]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456", "Pack", "1", null)]
    [InlineData("pack", " ", "1", null)]
    [InlineData("pack", "Pack", "0", null)]
    [InlineData("pack", "Pack", "-1", null)]
    [InlineData("pack", "Pack", "1.999", null)]
    [InlineData("pack", "Pack", "1000000001", null)]
    [InlineData("pack", "Pack", "1", "[1]")]
    public async Task InvalidSpecification_IsRefused(string key, string name, string price, string? metadata)
    {
        var plugin = NewSeller();
        var spec = new PluginOfferSpec(
            key, name, null, decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), true, metadata);

        (await SaveAsync(plugin, spec)).Failure.Should().Be(PluginHostAccessFailure.InvalidRequest);
        (await ListAsync(plugin, Admin(plugin))).Value.Should().BeEmpty();
    }

    /// <summary>A removed offer leaves the list but keeps its product, and saving the key again brings the same product back.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task RemovedOffer_IsRetiredAndRestoredOnTheSameProduct()
    {
        var plugin = NewSeller();
        var saved = (await SaveAsync(plugin, Spec("pack", 5m))).Value!;

        using (var scope = factory.Services.CreateScope())
        {
            (await Service(scope, plugin).RemoveAsync(Admin(plugin), "pack", CancellationToken.None)).Should().BeNull();
        }

        (await ListAsync(plugin, Admin(plugin))).Value.Should().BeEmpty();
        var retired = await ProductAsync(saved.ProductId);
        retired.Status.Should().Be(ProductStatus.Inactive);
        retired.IsOfferRemoved.Should().BeTrue();

        (await SaveAsync(plugin, Spec("pack", 6m))).Value!.ProductId.Should().Be(saved.ProductId);
        (await ListAsync(plugin, Admin(plugin))).Value.Should().ContainSingle().Which.Price.Should().Be(6m);
    }

    /// <summary>A client sees only what can be bought, and nothing without the ordering permission.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ClientList_HoldsOnlyWhatTheClientCanBuy()
    {
        var plugin = NewSeller();
        await SaveAsync(plugin, Spec("on", 5m) with { Metadata = """{"credits":500}""" });
        await SaveAsync(plugin, Spec("off", 7m) with { Active = false });
        var seeded = await ClientsTestSeeds.RegisterClientAsync(factory, "plugin-sales-list");

        var offers = (await ListAsync(plugin, Client(plugin, seeded.ClientId))).Value!;
        var withoutRight = (await ListAsync(
            plugin, Client(plugin, seeded.ClientId, ClientPermission.All & ~ClientPermission.PlaceNewOrders))).Value!;

        var offer = offers.Should().ContainSingle().Subject;
        offer.Key.Should().Be("on");
        CreditsOf(offer.Metadata).Should().Be(500);
        withoutRight.Should().BeEmpty();
    }

    /// <summary>Staff cannot take the SKU away from a product a plugin owns.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task UpdateProduct_CannotChangeTheSkuOfAnOwnedProduct()
    {
        var plugin = NewSeller();
        var saved = (await SaveAsync(plugin, Spec("pack", 5m))).Value!;
        var product = await ProductAsync(saved.ProductId);

        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync<Result>(
            new UpdateProductCommand(
                product.Id, product.Name, null, null, product.Slug, null, [], null, Sku: "something-else"),
            CancellationToken.None);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.PRODUCT_SKU_OWNED_BY_PLUGIN);
    }

    /// <summary>
    /// A bought offer goes order, invoice, payment, fulfilment record, plugin: the plugin gets a line without a billing
    /// cycle, and the service is active with no server and nothing left to renew.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task BoughtOffer_ReachesTheFulfilmentPluginAndNeverRenews()
    {
        await OrdersTestSeeds.EnableBankTransferAsync(factory);
        var plugin = NewSeller();
        var spec = Spec("pack", 15m) with { Metadata = """{"credits":500}""" };
        var saved = (await SaveAsync(plugin, spec)).Value!;
        CreditsOf(saved.Metadata).Should().Be(500);
        using var scenario = new FulfilmentScenario(factory, configure: services =>
        {
            services.RemoveAll<IPluginOfferGate>();
            services.AddSingleton<IPluginOfferGate>(new FakePluginOfferGate());
        });
        var owner = await ClientsTestSeeds.RegisterClientAsync(factory, "plugin-sales-buy");

        var buyer = scenario.Host.CreateClient();
        buyer.DefaultRequestHeaders.Authorization = owner.Client.DefaultRequestHeaders.Authorization;

        var placed = await buyer.PostAsJsonAsync("/api/orders", new
        {
            paymentMethod = "bank_transfer",
            items = new[] { new { productId = saved.ProductId, billingCycle = nameof(BillingCycle.Monthly) } },
        });
        placed.StatusCode.Should().Be(HttpStatusCode.Created);
        var orderId = (await placed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderId").GetInt32();
        var invoiceId = await InvoiceOfOrderAsync(orderId);

        // Changed after the order: the paid line still tells the plugin what was ordered.
        await SaveAsync(plugin, spec with { Metadata = """{"credits":900}""" });

        var admin = scenario.Host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new("Bearer", await factory.GetAdminTokenAsync());
        await BillingTestSeeds.MarkPaidAsync(admin, invoiceId, 15m);
        (await admin.PostAsync($"/api/orders/{orderId}/accept", content: null)).IsSuccessStatusCode.Should().BeTrue();
        await scenario.RunPassAsync();

        scenario.Plugin.LastPaid.Should().NotBeNull();
        var line = scenario.Plugin.LastPaid!.Lines.Should().ContainSingle().Subject;
        line.BillingCycle.Should().BeNull();
        CreditsOf(line.Metadata).Should().Be(500);
        (await scenario.ReadAsync(invoiceId, FulfilmentKind.Paid)).PluginId.Should().Be(scenario.PluginId);
        using var scope = factory.Services.CreateScope();
        var service = await scope.ServiceProvider.GetRequiredService<AppDbContext>().ClientServices
            .AsNoTracking().SingleAsync(s => s.ProductId == saved.ProductId);
        service.Status.Should().Be(ServiceStatus.Active);
        service.IsOneTime.Should().BeTrue();
        service.ServerId.Should().BeNull();
        service.ProvisioningRef.Should().BeNull();
        service.NextRenewalAt.Should().BeNull();
        var provisioned = await scope.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync<Result>(new ProvisionServiceCommand(service.Id), CancellationToken.None);
        provisioned.ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_ONE_TIME_NOTHING_TO_MANAGE);
    }

    /// <summary>An offer whose plugin is not loaded is neither in the catalogue nor sold, and never ordered directly.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task OfferOfAPluginThatIsOff_IsNeitherListedNorSold()
    {
        await OrdersTestSeeds.EnableBankTransferAsync(factory);
        var saved = (await SaveAsync(NewSeller(), Spec("pack", 15m))).Value!;
        var owner = await ClientsTestSeeds.RegisterClientAsync(factory, "plugin-sales-off");

        var catalogue = await owner.Client.GetFromJsonAsync<JsonElement>("/api/public/products");
        var placed = await owner.Client.PostAsJsonAsync("/api/orders", new
        {
            paymentMethod = "bank_transfer",
            items = new[] { new { productId = saved.ProductId, billingCycle = nameof(BillingCycle.Monthly) } },
        });
        var direct = await owner.Client.PostAsJsonAsync(
            "/api/me/services", new { productId = saved.ProductId, billingCycle = nameof(BillingCycle.Monthly) });

        catalogue.EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).Should().NotContain(saved.ProductId);
        (await placed.Content.ReadAsStringAsync()).Should().Contain(HostpanelErrorCodes.PRODUCT_OFFER_UNAVAILABLE);
        (await direct.Content.ReadAsStringAsync()).Should().Contain(HostpanelErrorCodes.PRODUCT_ONE_TIME_CHECKOUT_ONLY);
    }

    /// <summary>Staff cannot put a product back on sale while its plugin holds the offer as removed.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task UpdateProduct_CannotUnhideARemovedOffer()
    {
        var plugin = NewSeller();
        var saved = (await SaveAsync(plugin, Spec("pack", 5m))).Value!;
        using (var removing = factory.Services.CreateScope())
        {
            await Service(removing, plugin).RemoveAsync(Admin(plugin), "pack", CancellationToken.None);
        }

        var product = await ProductAsync(saved.ProductId);
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync<Result>(
            new UpdateProductCommand(
                product.Id, product.Name, null, null, product.Slug, null, [], null, IsHidden: false),
            CancellationToken.None);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.PRODUCT_OFFER_REMOVED);
    }

    /// <summary>Reads the <c>credits</c> member of a metadata object.</summary>
    /// <param name="metadata">The JSON text.</param>
    /// <returns>The number.</returns>
    private static int CreditsOf(string? metadata)
    {
        using var document = JsonDocument.Parse(metadata!);
        return document.RootElement.GetProperty("credits").GetInt32();
    }

    /// <summary>Reads the invoice of an order.</summary>
    /// <param name="orderId">The order.</param>
    /// <returns>The invoice id.</returns>
    private async Task<int> InvoiceOfOrderAsync(int orderId)
    {
        using var scope = factory.Services.CreateScope();
        var invoiceId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Orders
            .AsNoTracking().Where(o => o.Id == orderId).Select(o => o.InvoiceId).SingleAsync();
        return invoiceId!.Value;
    }

    /// <summary>Builds a loaded plugin that serves endpoints and declares host access.</summary>
    /// <param name="hostAccess">The declared access; <c>sales</c> when omitted.</param>
    /// <param name="fulfils">Whether it declares that it is told about invoices.</param>
    /// <returns>The plugin.</returns>
    private static LoadedPlugin NewSeller(string[]? hostAccess = null, bool fulfils = true)
    {
        var id = $"seller-{Guid.NewGuid():N}"[..20];
        var basis = PluginActivationTestSeeds.Plugin(id, PluginType.App, typeof(FulfilmentEndpointsPlugin)).Manifest;
        var manifest = new PluginManifest
        {
            ManifestVersion = 2,
            Id = id,
            Name = $"Seller {id}",
            Version = basis.Version,
            Author = basis.Author,
            Description = basis.Description,
            Type = basis.Type,
            Category = basis.Category,
            EntryPoint = basis.EntryPoint,
            SdkVersion = basis.SdkVersion,
            Capabilities = fulfils
                ? [PluginCapabilities.Endpoints, PluginCapabilities.Fulfilment]
                : [PluginCapabilities.Endpoints],
            HostAccess = hostAccess ?? [PluginHostAccess.Sales],
        };

        return new LoadedPlugin(manifest, typeof(FulfilmentEndpointsPlugin), PluginViewDocuments.None);
    }

    /// <summary>A specification with a plain name.</summary>
    /// <param name="key">The key.</param>
    /// <param name="price">The price.</param>
    /// <returns>The specification.</returns>
    private static PluginOfferSpec Spec(string key, decimal price) => new(key, $"Pack {key}", null, price);

    /// <summary>An admin call of a plugin.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <returns>The binding.</returns>
    private static PluginCallBinding Admin(LoadedPlugin plugin) =>
        PluginCallBinding.WithoutClient(plugin.Manifest.Id);

    /// <summary>A client call of a plugin.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <param name="clientId">The client.</param>
    /// <param name="permissions">The caller's permissions.</param>
    /// <returns>The binding.</returns>
    private static PluginCallBinding Client(LoadedPlugin plugin, int clientId, ClientPermission permissions = ClientPermission.All) =>
        PluginCallBinding.ForClient(plugin.Manifest.Id, clientId, "sales-test-client-ref", permissions);

    /// <summary>Builds the service over a registry holding the plugin.</summary>
    /// <param name="scope">The scope that supplies the database, bus and currencies.</param>
    /// <param name="plugin">The plugin.</param>
    /// <returns>The service.</returns>
    private PluginSalesService Service(IServiceScope scope, LoadedPlugin plugin)
    {
        var sp = scope.ServiceProvider;
        var resolver = new PluginEndpointResolver(
            PluginActivationTestSeeds.Activator(factory, sp.GetRequiredService<AppDbContext>()),
            PluginActivationTestSeeds.Registry(plugin));
        return new PluginSalesService(
            sp.GetRequiredService<IHostpanelDbContext>(),
            sp.GetRequiredService<IMessageBus>(),
            resolver,
            sp.GetRequiredService<IPayerCurrencyResolver>());
    }

    /// <summary>Saves an offer in a scope of its own.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <param name="spec">The offer.</param>
    /// <param name="binding">The call; an admin call when omitted.</param>
    /// <returns>The outcome.</returns>
    private async Task<PluginHostOutcome<PluginOffer>> SaveAsync(
        LoadedPlugin plugin, PluginOfferSpec spec, PluginCallBinding? binding = null)
    {
        using var scope = factory.Services.CreateScope();
        return await Service(scope, plugin).SaveAsync(binding ?? Admin(plugin), spec, CancellationToken.None);
    }

    /// <summary>Lists offers in a scope of its own.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <param name="binding">The call.</param>
    /// <returns>The outcome.</returns>
    private async Task<PluginHostOutcome<IReadOnlyList<PluginOffer>>> ListAsync(LoadedPlugin plugin, PluginCallBinding binding)
    {
        using var scope = factory.Services.CreateScope();
        return await Service(scope, plugin).ListAsync(binding, CancellationToken.None);
    }

    /// <summary>Reads a product as the database holds it.</summary>
    /// <param name="productId">The product.</param>
    /// <returns>The product, untracked.</returns>
    private async Task<Product> ProductAsync(int productId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products
            .AsNoTracking().SingleAsync(p => p.Id == productId);
    }
}
