using Innovayse.Hostpanel.Application.Billing.Commands.ApplyPaidRenewals;
using Innovayse.Hostpanel.Application.Billing.Commands.RaiseClientRenewalInvoices;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// <see cref="RaiseClientRenewalInvoicesCommand"/> against Postgres: one client's services and
/// domains inside the lead time (the default 14 days) are invoiced exactly once for their next
/// period, priced and credited, and nothing is extended by raising the invoice.
/// <para>
/// Every test runs on a host whose domain-event gate is suppressed, so a credit-paid invoice does
/// not reach the <c>RenewalPaymentReceivedHandler</c> fast path: what a test observes is what the
/// command itself did.
/// </para>
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class RaiseClientRenewalInvoicesTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The staff address the alert tests read mail back for.</summary>
    private const string AdminEmail = "renewals-ops@example.test";

    /// <summary>Builds a host with a suppressed event gate and a fake SMTP relay.</summary>
    /// <param name="sender">The fake relay the host's mail goes to.</param>
    /// <returns>The isolated host, on a clock standing at <see cref="TestMoments.Seeded"/>, which every row is seeded relative to.</returns>
    private ClockedHost Host(FakeEmailSender sender) =>
        new(factory, configure: builder => EventHandlerTestHost.UseFakeRelay(builder, sender, adminEmail: AdminEmail));

    /// <summary>Seeds a client with no credit and default settings.</summary>
    /// <param name="context">The data context to seed through.</param>
    /// <returns>The saved client (still tracked).</returns>
    private static async Task<Client> SeedClientAsync(IHostpanelDbContext context)
    {
        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        context.Clients.Add(client);
        await context.SaveChangesAsync(CancellationToken.None);
        return client;
    }

    /// <summary>Seeds a product and one active <see cref="ClientService"/> renewing at the given moment.</summary>
    /// <param name="context">The data context to seed through.</param>
    /// <param name="nextRenewalAt">The service's recorded next renewal date.</param>
    /// <param name="cycle">The service's billing cycle.</param>
    /// <param name="autoRenew">Whether the service renews automatically.</param>
    /// <param name="clientId">The owning client, or <see langword="null"/> to seed a new one.</param>
    /// <param name="recurringAmount">The service's recurring price.</param>
    /// <param name="type">The product's type.</param>
    /// <param name="sku">The product's SKU, which is unique across products, or <see langword="null"/> for none.</param>
    /// <param name="options">The priced options chosen on the service, or <see langword="null"/> for none.</param>
    /// <returns>
    /// The client id, the seeded service, and the renewal date as Postgres actually stored it,
    /// truncated to microseconds, so comparisons after a reload never fail on a dropped tick.
    /// </returns>
    private static async Task<SeededRenewalService> SeedServiceAsync(
        IHostpanelDbContext context, DateTimeOffset nextRenewalAt, BillingCycle cycle = BillingCycle.Monthly,
        bool autoRenew = true, int? clientId = null, decimal recurringAmount = 5m, ProductType type = ProductType.SharedHosting,
        string? sku = null, IReadOnlyList<ServiceOptionTerms>? options = null)
    {
        var ownerId = clientId ?? (await SeedClientAsync(context)).Id;

        var group = ProductGroup.Create($"raise-renewals-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(group);
        await context.SaveChangesAsync(CancellationToken.None);

        var product = Product.Create(group.Id, "Starter", null, null, null, null, type, 5m, 50m, TestMoments.Seeded);
        product.SetSku(sku);
        product.SetMetadata("{\"tier\":\"basic\"}");
        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);

        var service = options is null
            ? ClientService.Create(ownerId, product.Id, cycle, TestMoments.Seeded)
            : ClientService.CreateOrdered(
                ownerId, product.Id, cycle, null, 5m, recurringAmount, null, null, TestMoments.Seeded, options: options);
        await ServicesTestSeeds.AddActivatedAsync(context, service, "panel-ref", TestMoments.Seeded);
        service.ChangeBillingTerms(new ServiceBillingTerms(
            BillingCycle: cycle, Quantity: 1, FirstPaymentAmount: 5m,
            RecurringAmount: recurringAmount, NextRenewalAt: nextRenewalAt, PaymentMethod: null,
            PromotionCode: null, SubscriptionId: null));
        service.ConfigureAutomation(autoRenew, false, null, false, null);

        await context.SaveChangesAsync(CancellationToken.None);

        var stored = await context.ClientServices.AsNoTracking()
            .Where(s => s.Id == service.Id)
            .Select(s => s.NextRenewalAt)
            .FirstAsync(CancellationToken.None);

        return new(ownerId, service, stored);
    }

    /// <summary>
    /// Seeds an active, auto-renewing domain on a TLD of its own, and that TLD's configuration
    /// with the given renewal prices.
    /// </summary>
    /// <param name="context">The data context to seed through.</param>
    /// <param name="clientId">The owning client.</param>
    /// <param name="expiresAt">The domain's expiry.</param>
    /// <param name="sellRenew">The TLD's renewal sell prices keyed by years.</param>
    /// <param name="sellCurrency">The currency the TLD's sell prices are in.</param>
    /// <param name="registrationPeriod">The domain's registration period in years.</param>
    /// <returns>The seeded domain and its expiry as Postgres stored it.</returns>
    private static async Task<SeededRenewableDomain> SeedDomainAsync(
        IHostpanelDbContext context, int clientId, DateTimeOffset expiresAt, Dictionary<int, decimal> sellRenew,
        string sellCurrency = "USD", int registrationPeriod = 1)
    {
        var tld = $"r{Guid.NewGuid():N}"[..12];
        var config = TldConfig.Create(tld, TestRegistrarModules.First, "USD", sellCurrency, true, 0, []);
        config.UpdateSellPrices([], [], sellRenew);
        context.TldConfigs.Add(config);

        var domain = RegisteredDomain.Register(
            clientId, $"example.{tld}", TestMoments.Seeded, expiresAt, autoRenew: true, whoisPrivacy: false, registrationPeriod: registrationPeriod, priceCurrency: TestCurrencies.Base);
        await DomainsTestSeeds.AddActivatedAsync(context, domain, "REF-STUB", domain.ExpiresAt, TestMoments.Seeded);
        await context.SaveChangesAsync(CancellationToken.None);

        var stored = await context.Domains.AsNoTracking()
            .Where(d => d.Id == domain.Id)
            .Select(d => d.ExpiresAt)
            .FirstAsync(CancellationToken.None);
        return new(domain, stored);
    }

    /// <summary>Raises the client's renewal invoices.</summary>
    /// <param name="bus">The message bus.</param>
    /// <param name="clientId">The client.</param>
    /// <returns>The command's result.</returns>
    private static Task<Result<int>> RaiseAsync(IMessageBus bus, int clientId) =>
        bus.InvokeAsync<Result<int>>(new RaiseClientRenewalInvoicesCommand(clientId), CancellationToken.None);

    /// <summary>Reads the client's invoices back from the database, with their lines.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="clientId">The client.</param>
    /// <returns>The stored invoices, oldest first.</returns>
    private static Task<List<Invoice>> InvoicesOfAsync(IHostpanelDbContext context, int clientId) =>
        context.Invoices.AsNoTracking().Include(i => i.Items)
            .Where(i => i.ClientId == clientId)
            .OrderBy(i => i.Id)
            .ToListAsync(CancellationToken.None);

    /// <summary>Reads a service back from the database, not the scope's identity map.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="id">The service id.</param>
    /// <returns>The stored service.</returns>
    private static Task<ClientService> ReloadServiceAsync(IHostpanelDbContext context, int id) =>
        context.ClientServices.AsNoTracking().FirstAsync(s => s.Id == id, CancellationToken.None);

    /// <summary>Polls the fake relay for a staff mail naming <paramref name="domainName"/> (the alert is published, not invoked).</summary>
    /// <param name="sender">The fake relay.</param>
    /// <param name="domainName">The domain the mail must name.</param>
    /// <param name="attempts">How many 200 ms polls to make before giving up.</param>
    /// <returns>The matching staff mails received.</returns>
    private static async Task<IReadOnlyList<EmailMessage>> WaitForAlertAsync(FakeEmailSender sender, string domainName, int attempts = 50)
    {
        bool Matches(EmailMessage m) => m.To == AdminEmail && m.Subject.Contains(domainName, StringComparison.Ordinal);

        for (var i = 0; i < attempts && !sender.Sent.Any(Matches); i++)
        {
            await Task.Delay(200);
        }

        return sender.Sent.Where(Matches).ToList();
    }

    /// <summary>A service inside the lead time gets one renewal line for exactly its next period, due on its renewal date.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ServiceInsideLeadTime_IsInvoicedOnce()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, start) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10));

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Status.Should().Be(InvoiceStatus.Unpaid);
        invoice.DueDate.Should().Be(start);
        invoice.Currency.Should().Be("USD");
        var line = invoice.Items.Should().ContainSingle().Subject;
        line.ClientServiceId.Should().Be(service.Id);
        line.RegisteredDomainId.Should().BeNull();
        line.Description.Should().Be("Renewal: Starter");
        line.Amount.Should().Be(5m);
        line.RenewalPeriodStart.Should().Be(start);
        line.RenewalPeriodEnd.Should().Be(start!.Value.AddMonths(1));
        line.RenewalAppliedAt.Should().BeNull();

        // Raising is not paying: the renewal date only moves when the line is paid and applied.
        (await ReloadServiceAsync(context, service.Id)).NextRenewalAt.Should().Be(start);

        var again = await RaiseAsync(bus, clientId);

        again.IsSuccess.Should().BeTrue();
        again.Value.Should().Be(0);
        (await InvoicesOfAsync(context, clientId)).Should().ContainSingle();
    }

    /// <summary>
    /// A service with configurable options is invoiced on a base line (the recurring amount less the options) plus one
    /// plain line per costing option, so the total is the service's recurring amount; only the base line is a renewal
    /// line, so the period is applied once. An option that costs nothing gets no line.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ServiceWithOptions_IsInvoicedOnABaseLineAndOneLinePerOption()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        ServiceOptionTerms[] options =
        [
            new(1, 11, "Disk", "10 GB", 1, null, 3m),
            new(2, null, "IPs", null, 2, null, 4m),
            new(3, null, "Hostname", null, 1, "web.example.test", 0.5m),
            new(4, 44, "Backups", "None", 1, null, 0m),
        ];
        var (clientId, service, start) = await SeedServiceAsync(
            context, TestMoments.Seeded.AddDays(10), recurringAmount: 20m, options: options);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Items.Select(l => (l.Description, l.Amount)).Should().Equal(
            ("Renewal: Starter", 12.5m),
            ("Renewal: Starter - Disk: 10 GB", 3m),
            ("Renewal: Starter - IPs x 2", 4m),
            ("Renewal: Starter - Hostname: web.example.test", 0.5m));
        invoice.SubTotal.Should().Be(20m);
        invoice.Items.Should().OnlyContain(l => l.ClientServiceId == service.Id);
        invoice.Items.Where(l => l.RenewalPeriodStart != null).Should().ContainSingle()
            .Which.RenewalPeriodStart.Should().Be(start);
    }

    /// <summary>Options that add up to more than the recurring amount (an amount edited below them) are not itemised: one line, the same total.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ServiceWhoseOptionsExceedItsAmount_IsInvoicedOnOneLine()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, _) = await SeedServiceAsync(
            context, TestMoments.Seeded.AddDays(10), recurringAmount: 10m, options: [new(1, 11, "Disk", "10 GB", 1, null, 6m)]);
        service.ChangeBillingTerms(new ServiceBillingTerms(
            BillingCycle: BillingCycle.Monthly, Quantity: 1, FirstPaymentAmount: 5m,
            RecurringAmount: 4m, NextRenewalAt: service.NextRenewalAt, PaymentMethod: null,
            PromotionCode: null, SubscriptionId: null));
        await context.SaveChangesAsync(CancellationToken.None);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        var line = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject.Items.Should().ContainSingle().Subject;
        line.Description.Should().Be("Renewal: Starter");
        line.Amount.Should().Be(4m);
    }

    /// <summary>
    /// A service on any cycle is invoiced for exactly one period of that cycle: the line covers the
    /// months the cycle names, bills the service's own recurring amount, and keeps the cycle on its
    /// product snapshot. The cycles added after monthly and annual renew like the first two.
    /// </summary>
    /// <param name="cycle">The service's billing cycle.</param>
    /// <param name="months">The months one period of that cycle covers.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(BillingCycle.Monthly, 1)]
    [InlineData(BillingCycle.Annual, 12)]
    [InlineData(BillingCycle.Quarterly, 3)]
    [InlineData(BillingCycle.SemiAnnual, 6)]
    [InlineData(BillingCycle.Biennial, 24)]
    public async Task ServiceOnAnyCycle_IsInvoicedForOnePeriodOfThatCycle(BillingCycle cycle, int months)
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, start) = await SeedServiceAsync(
            context, TestMoments.Seeded.AddDays(10), cycle, recurringAmount: 42.5m);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        var line = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject.Items.Should().ContainSingle().Subject;
        line.ClientServiceId.Should().Be(service.Id);
        line.Amount.Should().Be(42.5m);
        line.RenewalPeriodStart.Should().Be(start);
        line.RenewalPeriodEnd.Should().Be(start!.Value.AddMonths(months));
        line.ProductSnapshot!.BillingCycle.Should().Be(cycle);
    }

    /// <summary>
    /// A service's renewal line keeps a copy of its product as it is sold now, on the service's cycle, so a
    /// fulfilment plugin told about the paid renewal delivers the same as for the first order.
    /// </summary>
    /// <param name="type">The product's type.</param>
    /// <param name="digital">Whether the snapshot must flag the product as digital.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(ProductType.SharedHosting, false)]
    [InlineData(ProductType.Digital, true)]
    public async Task ServiceRenewalLine_CarriesTheProductSnapshot(ProductType type, bool digital)
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var sku = $"snap-{Guid.NewGuid():N}";
        var (clientId, service, _) = await SeedServiceAsync(
            context, TestMoments.Seeded.AddDays(10), BillingCycle.Annual, type: type, sku: sku);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        var snapshot = invoice.Items.Should().ContainSingle().Which.ProductSnapshot!;
        snapshot.Should().BeEquivalentTo(
            new ProductSnapshot(service.ProductId, BillingCycle.Annual, digital, sku.ToUpperInvariant(), Metadata: null, GracePeriodDays: Product.DefaultGracePeriodDays),
            options => options.Excluding(s => s.Metadata));

        // The database normalises the JSON text (spacing), so the metadata is compared by content, not by characters.
        System.Text.Json.JsonDocument.Parse(snapshot.Metadata!).RootElement.GetProperty("tier").GetString().Should().Be("basic");
        invoice.HasDigitalItems.Should().Be(digital);
    }

    /// <summary>A service's renewal line keeps the product's VAT digital service flag, so the invoice can be taxed at the client's country rate.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ServiceRenewalLine_CarriesTheDigitalServiceFlag()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10), BillingCycle.Annual);
        var product = await context.Products.SingleAsync(p => p.Id == service.ProductId);
        product.SetDigitalService(true);
        await context.SaveChangesAsync(CancellationToken.None);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Items.Should().ContainSingle().Which.IsDigitalService.Should().BeTrue();
    }

    /// <summary>A service outside the lead time is not invoiced yet.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ServiceOutsideLeadTime_IsNotInvoiced()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, _, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(20));

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, clientId)).Should().BeEmpty();
    }

    /// <summary>AutoRenew off, AutoTerminateEndOfCycle or an open cancellation request all skip.</summary>
    /// <param name="why">Which of the three reasons the service is seeded with.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("autorenew")]
    [InlineData("terminate")]
    [InlineData("cancel")]
    public async Task Skips(string why)
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var due = TestMoments.Seeded.AddDays(10);
        var (clientId, service, _) = why switch
        {
            "autorenew" => await SeedServiceAsync(context, due, autoRenew: false),
            _ => await SeedServiceAsync(context, due),
        };

        if (why == "terminate")
        {
            service.ChangeBillingTerms(new ServiceBillingTerms(
                BillingCycle: service.BillingCycle, Quantity: 1, FirstPaymentAmount: 5m,
                RecurringAmount: service.RecurringAmount, NextRenewalAt: service.NextRenewalAt, PaymentMethod: null,
                PromotionCode: null, SubscriptionId: null));
            service.ConfigureAutomation(true, false, null, true, "Leaving");
            await context.SaveChangesAsync(CancellationToken.None);
        }
        else if (why == "cancel")
        {
            context.CancellationRequests.Add(CancellationRequest.Create(service.Id, CancellationType.EndOfBillingPeriod, "Leaving"));
            await context.SaveChangesAsync(CancellationToken.None);
        }

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, clientId)).Should().BeEmpty();
    }

    /// <summary>An open renewal invoice blocks a second one even after staff edit the renewal date.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task OpenInvoice_BlocksAfterDateEdit()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, start) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10));
        (await RaiseAsync(bus, clientId)).Value.Should().Be(1);

        // Staff move the renewal date a few days on, still inside the lead time: a new period
        // start, so only the "open invoice" half of the duplicate rule can stop a second bill.
        service.ChangeBillingTerms(new ServiceBillingTerms(
            BillingCycle: service.BillingCycle, Quantity: 1, FirstPaymentAmount: 5m,
            RecurringAmount: service.RecurringAmount, NextRenewalAt: start!.Value.AddDays(3), PaymentMethod: null,
            PromotionCode: null, SubscriptionId: null));
        await context.SaveChangesAsync(CancellationToken.None);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, clientId)).Should().ContainSingle();
    }

    /// <summary>A cancelled renewal invoice does not block its period.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CancelledInvoice_IsReRaised()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, start) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10));
        (await RaiseAsync(bus, clientId)).Value.Should().Be(1);
        var first = await context.Invoices.FirstAsync(i => i.ClientId == clientId, CancellationToken.None);
        first.Cancel(TestMoments.Seeded);
        await context.SaveChangesAsync(CancellationToken.None);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        var invoices = await InvoicesOfAsync(context, clientId);
        invoices.Should().HaveCount(2);
        invoices[0].Status.Should().Be(InvoiceStatus.Cancelled);
        invoices[1].Status.Should().Be(InvoiceStatus.Unpaid);
        var line = invoices[1].Items.Should().ContainSingle().Subject;
        line.ClientServiceId.Should().Be(service.Id);
        line.RenewalPeriodStart.Should().Be(start);
    }

    /// <summary>The renewal invoice is taxed at the rate of the client's country, fixed on the invoice.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CountryRule_TaxesTheRenewalInvoice()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        await TaxRuleTestSeeds.CreateAsync(admin, "MT", null, 18m);
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        client.UpdateAddress(null, null, null, null, null, "MT");
        await context.SaveChangesAsync(CancellationToken.None);
        await SeedServiceAsync(context, TestMoments.Seeded.AddDays(5), clientId: client.Id);

        var result = await RaiseAsync(bus, client.Id);

        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, client.Id)).Single();
        invoice.TaxRate.Should().Be(18m);
        invoice.Tax.Should().Be(Math.Round(invoice.SubTotal * 0.18m, 2, MidpointRounding.AwayFromZero));
        invoice.Total.Should().Be(invoice.SubTotal + invoice.Tax);
    }

    /// <summary>
    /// The renewal invoice of a digital service for a consumer in another EU member state is taxed at that country's standard
    /// VAT rate in force on the invoice date, not at a tax rule, and the rate is fixed on the invoice.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DigitalService_ForAConsumerInAnotherMemberState_IsTaxedAtTheirCountrysVatRate()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        client.UpdateAddress(null, null, null, null, null, "LU");
        var (_, service, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(5), clientId: client.Id);
        (await context.Products.SingleAsync(p => p.Id == service.ProductId)).SetDigitalService(true);
        await context.SaveChangesAsync(CancellationToken.None);

        await VatRateTestSeeds.SetSellerCountryAsync(factory, "DE");
        try
        {
            var result = await RaiseAsync(bus, client.Id);

            result.Value.Should().Be(1);
        }
        finally
        {
            await VatRateTestSeeds.SetSellerCountryAsync(factory, string.Empty);
        }

        var invoice = (await InvoicesOfAsync(context, client.Id)).Single();
        invoice.TaxRate.Should().Be(17m);
        invoice.Total.Should().Be(invoice.SubTotal + invoice.Tax);
    }

    /// <summary>SeparateInvoices gives one invoice per line.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SeparateInvoices_OnePerLine()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);

        // The same Client method UpdateClientHandler calls for the admin's "separate invoices" switch.
        client.UpdateSettings(
            overdueNotices: true, taxExempt: false, taxId: null, taxExemptionReason: null, separateInvoices: true,
            disableCcProcessing: false, marketingOptIn: false, statusUpdate: true, allowSso: false);
        await context.SaveChangesAsync(CancellationToken.None);
        var (_, first, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(5), clientId: client.Id);
        var (_, second, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(9), clientId: client.Id);

        var result = await RaiseAsync(bus, client.Id);

        result.Value.Should().Be(2);
        var invoices = await InvoicesOfAsync(context, client.Id);
        invoices.Should().HaveCount(2);
        invoices.Should().AllSatisfy(i => i.Items.Should().ContainSingle());
        invoices.SelectMany(i => i.Items).Select(l => l.ClientServiceId).Should().BeEquivalentTo(new int?[] { first.Id, second.Id });

        // Each invoice is due on its own line's period start, not the earliest of the client's.
        invoices.Should().AllSatisfy(i => i.DueDate.Should().Be(i.Items.Single().RenewalPeriodStart!.Value));
    }

    /// <summary>Without SeparateInvoices, every due line of a client goes on one invoice due on the earliest period start.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task OneInvoicePerClient_DueOnEarliestStart()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, _, earliest) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(5));
        await SeedServiceAsync(context, TestMoments.Seeded.AddDays(9), clientId: clientId);

        var result = await RaiseAsync(bus, clientId);

        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Items.Should().HaveCount(2);
        invoice.DueDate.Should().Be(earliest);
    }

    /// <summary>
    /// A period that already started (a back-dated renewal date) is not born overdue: the invoice is
    /// due after the normal payment window, now plus the lead time (14 days by default).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task BackDatedStart_DueAfterTheLeadTime()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, _, start) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(-5));

        var result = await RaiseAsync(bus, clientId);

        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Items.Single().RenewalPeriodStart.Should().Be(start);
        invoice.DueDate.Should().Be(host.Clock.GetUtcNow().AddDays(14));
    }

    /// <summary>
    /// A back-dated line sharing an invoice with a line that starts in three days is capped at that
    /// future start, so the back-dated one never pushes the other past its own period.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task BackDatedAndFutureStart_DueOnTheFutureStart()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, _, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(-5));
        var (_, _, future) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(3), clientId: clientId);

        var result = await RaiseAsync(bus, clientId);

        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Items.Should().HaveCount(2);
        invoice.DueDate.Should().Be(future);
    }

    /// <summary>A cancelled domain renewal invoice does not block its period, and the open one raised after it does.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CancelledDomainInvoice_IsReRaisedOnceOnly()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, expiry) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(10), new() { [1] = 12m });
        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);
        var first = await context.Invoices.FirstAsync(i => i.ClientId == client.Id, CancellationToken.None);
        first.Cancel(TestMoments.Seeded);
        await context.SaveChangesAsync(CancellationToken.None);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);
        (await RaiseAsync(bus, client.Id)).Value.Should().Be(0);

        var invoices = await InvoicesOfAsync(context, client.Id);
        invoices.Should().HaveCount(2);
        invoices[0].Status.Should().Be(InvoiceStatus.Cancelled);
        invoices[1].Status.Should().Be(InvoiceStatus.Unpaid);
        var line = invoices[1].Items.Should().ContainSingle().Subject;
        line.RegisteredDomainId.Should().Be(domain.Id);
        line.RenewalPeriodStart.Should().Be(expiry);
    }

    /// <summary>A domain inside the lead time is priced from its TLD's renew price in the payer currency.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Domain_PricedFromTld()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, expiry) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(10), new() { [1] = 12m });

        var result = await RaiseAsync(bus, client.Id);

        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, client.Id)).Should().ContainSingle().Subject;
        invoice.Currency.Should().Be("USD");
        invoice.DueDate.Should().Be(expiry);
        var line = invoice.Items.Should().ContainSingle().Subject;
        line.RegisteredDomainId.Should().Be(domain.Id);
        line.ClientServiceId.Should().BeNull();
        line.Amount.Should().Be(12m);
        line.RenewalPeriodStart.Should().Be(expiry);
        line.RenewalPeriodEnd.Should().Be(expiry.AddYears(1));

        // Nothing is renewed by raising the invoice.
        (await context.Domains.AsNoTracking().FirstAsync(d => d.Id == domain.Id)).ExpiresAt.Should().Be(expiry);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(0);
    }

    /// <summary>
    /// A domain whose TLD has no renew price is skipped, and staff are told on a checkpoint day
    /// (here 7 days left, a default reminder day).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Domain_NoPrice_AtCheckpoint_SkippedAndAlerted()
    {
        var sender = new FakeEmailSender();
        using var host = Host(sender);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);

        // The TLD is priced only for two years; the domain renews for one.
        var (domain, _) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(7).AddHours(-1), new() { [2] = 20m });

        var result = await RaiseAsync(bus, client.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, client.Id)).Should().BeEmpty();
        var mails = await WaitForAlertAsync(sender, domain.Name);
        mails.Should().ContainSingle();
        mails[0].Body.Should().Contain("No renew price");
    }

    /// <summary>
    /// Off a checkpoint day (5 days left: not the lead time, not a reminder day, not expiry day) the
    /// unpriced domain is skipped without a mail; the skip is still logged at Warning.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Domain_NoPrice_OffCheckpoint_SkippedWithoutAlert()
    {
        var sender = new FakeEmailSender();
        using var host = Host(sender);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, _) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(5).AddHours(-1), new() { [2] = 20m });

        var result = await RaiseAsync(bus, client.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, client.Id)).Should().BeEmpty();

        // A published alert lands within a second or two; ten polls (2 s) is the window it would use.
        (await WaitForAlertAsync(sender, domain.Name, attempts: 10)).Should().BeEmpty();
    }

    /// <summary>
    /// A domain already inside the window when the feature goes live (10 days left, no checkpoint)
    /// gets no mail that day, and still gets one when it reaches the next checkpoint (7 days left).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Domain_NoPrice_InsideWindowAtGoLive_AlertedAtNextCheckpoint()
    {
        var sender = new FakeEmailSender();
        using var host = Host(sender);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, _) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(10).AddHours(-1), new() { [2] = 20m });

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(0);
        (await WaitForAlertAsync(sender, domain.Name, attempts: 10)).Should().BeEmpty();

        // Three days later, as far as the domain is concerned: its expiry is now 7 days out.
        var later = TestMoments.Seeded.AddDays(7).AddHours(-1);
        await context.Domains.Where(d => d.Id == domain.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.ExpiresAt, later), CancellationToken.None);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(0);
        (await WaitForAlertAsync(sender, domain.Name)).Should().ContainSingle();
    }

    /// <summary>A sell price in another currency is converted at the stored rates and rounded to the payer's decimals.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Domain_SellCurrencyConvertedToPayer()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);

        // AMD is seeded at 0.00256410 USD: 5000 AMD = 12.8205 USD, rounded to 12.82.
        await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(10), new() { [1] = 5000m }, sellCurrency: "AMD");

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);

        var invoice = (await InvoicesOfAsync(context, client.Id)).Should().ContainSingle().Subject;
        invoice.Currency.Should().Be("USD");
        invoice.Items.Should().ContainSingle().Which.Amount.Should().Be(12.82m);
    }

    /// <summary>A sell currency with no currency row cannot be converted: the domain is skipped and staff are told why.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Domain_MissingCurrencyRow_Skipped()
    {
        var sender = new FakeEmailSender();
        using var host = Host(sender);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, _) = await SeedDomainAsync(
            context, client.Id, TestMoments.Seeded.AddDays(7).AddHours(-1), new() { [1] = 12m }, sellCurrency: "XYZ");

        var result = await RaiseAsync(bus, client.Id);

        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, client.Id)).Should().BeEmpty();
        var mails = await WaitForAlertAsync(sender, domain.Name);
        mails.Should().ContainSingle();
        mails[0].Body.Should().Contain("No exchange rate for XYZ");
    }

    /// <summary>A registration period of 0 is priced and invoiced as one year.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Domain_RegistrationPeriodZero_InvoicedAsOneYear()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, expiry) = await SeedDomainAsync(
            context, client.Id, TestMoments.Seeded.AddDays(10), new() { [1] = 12m }, registrationPeriod: 0);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);

        var line = (await InvoicesOfAsync(context, client.Id)).Single().Items.Should().ContainSingle().Subject;
        line.RegisteredDomainId.Should().Be(domain.Id);
        line.Amount.Should().Be(12m);
        line.RenewalPeriodEnd.Should().Be(expiry.AddYears(1));
    }

    /// <summary>
    /// A paid line whose renewal is not applied yet (a registrar claim left for staff) blocks a new
    /// invoice even after staff edit the expiry: that term is already paid for.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidUnappliedLine_BlocksAfterExpiryEdit()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, expiry) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(10), new() { [1] = 12m });
        var paid = Invoice.Create(client.Id, expiry, "USD", TestMoments.Seeded);
        paid.AddDomainRenewal($"{domain.Name} renewal", 12m, domain.Id, expiry, expiry.AddYears(1));
        context.Invoices.Add(paid);
        await context.SaveChangesAsync(CancellationToken.None);
        paid.RecordPaidHistory("t", TestMoments.Seeded);
        await context.SaveChangesAsync(CancellationToken.None);

        // Staff correct the expiry by two days, still inside the window: a new period start.
        var edited = expiry.AddDays(2);
        await context.Domains.Where(d => d.Id == domain.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.ExpiresAt, edited), CancellationToken.None);

        var result = await RaiseAsync(bus, client.Id);

        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, client.Id)).Should().ContainSingle();
    }

    /// <summary>A paid invoice whose line for this exact period was applied blocks the period.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidSamePeriod_Blocks()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, start) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10));
        var paid = Invoice.Create(clientId, start!.Value, "USD", TestMoments.Seeded);
        paid.AddServiceRenewal("Starter renewal", 5m, service.Id, start!.Value, start!.Value.AddMonths(1));
        context.Invoices.Add(paid);
        await context.SaveChangesAsync(CancellationToken.None);
        paid.RecordPaidHistory("t", TestMoments.Seeded);
        paid.Items.Single().MarkRenewalApplied(TestMoments.Seeded);
        await context.SaveChangesAsync(CancellationToken.None);

        (await RaiseAsync(bus, clientId)).Value.Should().Be(0);
        (await InvoicesOfAsync(context, clientId)).Should().ContainSingle();
    }

    /// <summary>A refunded invoice for this exact period blocks it: a refunded term is re-billed only by hand.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RefundedSamePeriod_Blocks()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, service, start) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10));
        var refunded = Invoice.Create(clientId, start!.Value, "USD", TestMoments.Seeded);
        refunded.AddServiceRenewal("Starter renewal", 5m, service.Id, start!.Value, start!.Value.AddMonths(1));
        context.Invoices.Add(refunded);
        await context.SaveChangesAsync(CancellationToken.None);
        refunded.RecordPaidHistory("t", TestMoments.Seeded);
        refunded.Refund();
        await context.SaveChangesAsync(CancellationToken.None);

        (await RaiseAsync(bus, clientId)).Value.Should().Be(0);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Status.Should().Be(InvoiceStatus.Refunded);
    }

    /// <summary>A service with a negative price is skipped; the client's other renewals are still raised.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NegativeAmountService_Skipped_OthersInvoiced()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (clientId, _, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(5), recurringAmount: -1m);
        var (_, good, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(9), clientId: clientId);

        var result = await RaiseAsync(bus, clientId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Items.Should().ContainSingle().Which.ClientServiceId.Should().Be(good.Id);
    }

    /// <summary>Credit pays part of the invoice and the balance goes down.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Credit_Partial()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        client.AddCredit(2m);
        await context.SaveChangesAsync(CancellationToken.None);
        await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10), clientId: client.Id);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);

        var invoice = (await InvoicesOfAsync(context, client.Id)).Should().ContainSingle().Subject;
        invoice.Credit.Should().Be(2m);
        invoice.Total.Should().Be(3m);
        invoice.Status.Should().Be(InvoiceStatus.Unpaid);
        (await context.Clients.AsNoTracking().FirstAsync(c => c.Id == client.Id)).CreditBalance.Should().Be(0m);

        // The sweep's own move is on the credit history: a credit-only line, the balance it left, tied to the invoice.
        var line = (await context.Transactions.AsNoTracking().Where(t => t.ClientId == client.Id && t.CreditMovement != null).ToListAsync())
            .Should().ContainSingle().Subject;
        line.CreditMovement.Should().Be(CreditMovementType.RenewalAutoApplied);
        line.CreditChange.Should().Be(-2m);
        line.BalanceAfter.Should().Be(0m);
        line.InvoiceId.Should().Be(invoice.Id);
        line.MovesMoney.Should().BeFalse();
    }

    /// <summary>Enough credit pays the invoice, writes no ledger row, and the renewal is applied.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Credit_Full_PaysAndApplies()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        client.AddCredit(10m);
        await context.SaveChangesAsync(CancellationToken.None);
        var (_, service, start) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10), clientId: client.Id);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);

        var invoice = (await InvoicesOfAsync(context, client.Id)).Should().ContainSingle().Subject;
        invoice.Status.Should().Be(InvoiceStatus.Paid);
        invoice.Credit.Should().Be(5m);
        invoice.Total.Should().Be(0m);
        invoice.IsPaidInFull.Should().BeTrue();
        (await context.Clients.AsNoTracking().FirstAsync(c => c.Id == client.Id)).CreditBalance.Should().Be(5m);

        // The money was booked when the credit was added; paying with it books nothing again.
        (await context.Transactions.AsNoTracking().Where(Transaction.MovedMoneyFilter).AnyAsync(t => t.InvoiceId == invoice.Id)).Should().BeFalse();

        // The fast path is suppressed on this host, so the command the payment event (or the daily
        // sweep) would send is sent here.
        var applied = await bus.InvokeAsync<Result>(new ApplyPaidRenewalsCommand(invoice.Id), CancellationToken.None);

        applied.IsSuccess.Should().BeTrue();
        (await ReloadServiceAsync(context, service.Id)).NextRenewalAt.Should().Be(start!.Value.AddMonths(1));
    }

    /// <summary>With <c>auto_apply_credit</c> off the credit balance is left alone.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AutoApplyCreditOff_LeavesCredit()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        client.AddCredit(10m);
        await context.SaveChangesAsync(CancellationToken.None);
        await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10), clientId: client.Id);

        var row = await context.Settings.FirstAsync(s => s.Key == BillingSettingKeys.AutoApplyCredit);
        row.UpdateValue("false");
        await context.SaveChangesAsync(CancellationToken.None);
        try
        {
            (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);

            var invoice = (await InvoicesOfAsync(context, client.Id)).Should().ContainSingle().Subject;
            invoice.Credit.Should().Be(0m);
            invoice.Total.Should().Be(5m);
            invoice.Status.Should().Be(InvoiceStatus.Unpaid);
            (await context.Clients.AsNoTracking().FirstAsync(c => c.Id == client.Id)).CreditBalance.Should().Be(10m);
        }
        finally
        {
            row.UpdateValue("true");
            await context.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>An unknown client is refused with <c>CLIENT_NOT_FOUND</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnknownClient_IsRefused()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        var result = await RaiseAsync(bus, int.MaxValue);

        result.IsFailure.Should().BeTrue();
        result.ErrorCode.Should().Be("CLIENT_NOT_FOUND");
    }

    /// <summary>
    /// A client renew order for the domain (its line carries no domain id or period) blocks the
    /// auto-renewal while it still bills the domain (its invoice unpaid, or paid with the order not
    /// fulfilled yet) and stops blocking once the order is fulfilled. Without the block the renew
    /// order's payment and the auto-renewal would each buy the same year.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task OpenRenewOrder_BlocksTheDomainUntilFulfilled()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, _) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(10), new() { [1] = 12m });

        // What PlaceOrderHandler leaves behind for a renew order: a plain invoice line, an order
        // item naming the domain, the order still Pending and linked to its invoice.
        var orderInvoice = Invoice.Create(client.Id, TestMoments.Seeded.AddDays(7), "USD", TestMoments.Seeded);
        orderInvoice.AddItem($"Domain renewal: {domain.Name}", 12m, 1);
        context.Invoices.Add(orderInvoice);
        await context.SaveChangesAsync(CancellationToken.None);
        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..20], client.Id, "bank-transfer", null, "USD", TestMoments.Seeded);
        order.AddItem(
            await DomainsTestSeeds.SeedHostingProductAsync(context), "Domain", BillingCycle.Annual, 12m, 12m, domain.Name, null, DomainAction.Renew, null, 1);
        order.LinkInvoice(orderInvoice.Id);
        context.Orders.Add(order);
        await context.SaveChangesAsync(CancellationToken.None);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(0, "the renew order's unpaid invoice bills the domain");

        orderInvoice.RecordPaidHistory("t", TestMoments.Seeded);
        await context.SaveChangesAsync(CancellationToken.None);
        (await RaiseAsync(bus, client.Id)).Value.Should().Be(0, "paid but not fulfilled: the registrar renewal is still pending");

        // Fulfilled. The expiry is left where it was on purpose, so the only thing that changed is
        // the order's state: normal behaviour resumes and the period is invoiced.
        order.Accept(TestMoments.Seeded);
        await context.SaveChangesAsync(CancellationToken.None);
        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);
        (await InvoicesOfAsync(context, client.Id)).Should().Contain(i => i.Items.Any(l => l.RegisteredDomainId == domain.Id));
    }

    /// <summary>A cancelled renew order does not block the auto-renewal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CancelledRenewOrder_DoesNotBlock()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);
        var (domain, _) = await SeedDomainAsync(context, client.Id, TestMoments.Seeded.AddDays(10), new() { [1] = 12m });

        var orderInvoice = Invoice.Create(client.Id, TestMoments.Seeded.AddDays(7), "USD", TestMoments.Seeded);
        orderInvoice.AddItem($"Domain renewal: {domain.Name}", 12m, 1);
        orderInvoice.Cancel(TestMoments.Seeded);
        context.Invoices.Add(orderInvoice);
        await context.SaveChangesAsync(CancellationToken.None);
        var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..20], client.Id, "bank-transfer", null, "USD", TestMoments.Seeded);
        order.AddItem(
            await DomainsTestSeeds.SeedHostingProductAsync(context), "Domain", BillingCycle.Annual, 12m, 12m, domain.Name, null, DomainAction.Renew, null, 1);
        order.LinkInvoice(orderInvoice.Id);
        order.Cancel();
        context.Orders.Add(order);
        await context.SaveChangesAsync(CancellationToken.None);

        (await RaiseAsync(bus, client.Id)).Value.Should().Be(1);
    }

    /// <summary>
    /// The conversion of a trial raises one invoice holding only the trial's line, for one month from the end of the
    /// trial and due on the date given, even while the client has another service and a domain due.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TrialConversion_RaisesOneInvoiceWithTheServiceLineDueAtTheGivenDate()
    {
        using var host = Host(new FakeEmailSender());
        var (clientId, trialId, _) = await TrialTestSeeds.SeedTrialAsync(host.Services, new TrialSeed(EndsAt: TestMoments.Seeded.AddDays(-1)));
        var (start, dueAt) = await TrialTestSeeds.BeginConversionAsync(host.Services, trialId, TestMoments.Seeded);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (_, other, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10), clientId: clientId);
        var (domain, _) = await SeedDomainAsync(context, clientId, TestMoments.Seeded.AddDays(10), new() { [1] = 12m });

        var result = await RaiseConversionAsync(bus, clientId, trialId, dueAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        var trialEndsAt = (await ReloadServiceAsync(context, trialId)).TrialEndsAt;
        trialEndsAt.Should().Be(start);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Status.Should().Be(InvoiceStatus.Unpaid);
        invoice.DueDate.Should().Be(dueAt);
        invoice.Total.Should().Be(10m);
        invoice.Currency.Should().Be("USD");
        dueAt.Should().Be(start.AddDays(3));
        var line = invoice.Items.Should().ContainSingle().Subject;
        line.ClientServiceId.Should().Be(trialId);
        line.RegisteredDomainId.Should().BeNull();
        line.Description.Should().Be("Renewal: Trial Starter");
        line.Amount.Should().Be(10m);
        line.RenewalPeriodStart.Should().Be(trialEndsAt);
        line.RenewalPeriodEnd.Should().Be(start.AddMonths(1));
        invoice.Items.Should().NotContain(l => l.ClientServiceId == other.Id || l.RegisteredDomainId == domain.Id);
    }

    /// <summary>Raising the conversion invoice twice raises it once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TrialConversion_Twice_RaisesOnce()
    {
        using var host = Host(new FakeEmailSender());
        var (clientId, trialId, _) = await TrialTestSeeds.SeedTrialAsync(host.Services, new TrialSeed(EndsAt: TestMoments.Seeded.AddDays(-1)));
        var (_, dueAt) = await TrialTestSeeds.BeginConversionAsync(host.Services, trialId, TestMoments.Seeded);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        (await RaiseConversionAsync(bus, clientId, trialId, dueAt)).Value.Should().Be(1);
        var again = await RaiseConversionAsync(bus, clientId, trialId, dueAt);

        again.IsSuccess.Should().BeTrue();
        again.Value.Should().Be(0);
        (await InvoicesOfAsync(context, clientId)).Should().ContainSingle();
    }

    /// <summary>A trial that is still running (not converted) raises nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TrialConversion_OfAnActiveTrial_RaisesNothing()
    {
        using var host = Host(new FakeEmailSender());
        var (clientId, trialId, _) = await TrialTestSeeds.SeedTrialAsync(host.Services, new TrialSeed(EndsAt: TestMoments.Seeded.AddDays(-1)));
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        var result = await RaiseConversionAsync(bus, clientId, trialId, TestMoments.Seeded.AddDays(3));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, clientId)).Should().BeEmpty();
    }

    /// <summary>A converted trial named under another client raises nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TrialConversion_OfAnotherClientsService_RaisesNothing()
    {
        using var host = Host(new FakeEmailSender());
        var (ownerId, trialId, _) = await TrialTestSeeds.SeedTrialAsync(host.Services, new TrialSeed(EndsAt: TestMoments.Seeded.AddDays(-1)));
        var (_, dueAt) = await TrialTestSeeds.BeginConversionAsync(host.Services, trialId, TestMoments.Seeded);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var stranger = await SeedClientAsync(context);

        var result = await RaiseConversionAsync(bus, stranger.Id, trialId, dueAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await InvoicesOfAsync(context, stranger.Id)).Should().BeEmpty();
        (await InvoicesOfAsync(context, ownerId)).Should().BeEmpty();
    }

    /// <summary>The daily sweep still leaves a converted trial awaiting payment out, while it bills the client's other service.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DailySweep_StillSkipsTheConversionService()
    {
        using var host = Host(new FakeEmailSender());
        var (clientId, trialId, _) = await TrialTestSeeds.SeedTrialAsync(host.Services, new TrialSeed(EndsAt: TestMoments.Seeded.AddDays(-1)));
        await TrialTestSeeds.BeginConversionAsync(host.Services, trialId, TestMoments.Seeded);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var (_, other, _) = await SeedServiceAsync(context, TestMoments.Seeded.AddDays(10), clientId: clientId);

        var result = await RaiseAsync(bus, clientId);

        result.Value.Should().Be(1);
        var invoice = (await InvoicesOfAsync(context, clientId)).Should().ContainSingle().Subject;
        invoice.Items.Should().ContainSingle().Which.ClientServiceId.Should().Be(other.Id);
    }

    /// <summary>A due date without a trial service is refused by the validator.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DueAtWithoutATrialService_IsRefused()
    {
        using var host = Host(new FakeEmailSender());
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var client = await SeedClientAsync(context);

        var act = () => bus.InvokeAsync<Result<int>>(
            new RaiseClientRenewalInvoicesCommand(client.Id, DueAt: TestMoments.Seeded.AddDays(3)), CancellationToken.None);

        await act.Should().ThrowAsync<FluentValidation.ValidationException>();
    }

    /// <summary>Raises the conversion invoice of a trial.</summary>
    /// <param name="bus">The message bus.</param>
    /// <param name="clientId">The client.</param>
    /// <param name="serviceId">The trial service.</param>
    /// <param name="dueAt">The invoice's due date.</param>
    /// <returns>The command's result.</returns>
    private static Task<Result<int>> RaiseConversionAsync(IMessageBus bus, int clientId, int serviceId, DateTimeOffset dueAt) =>
        bus.InvokeAsync<Result<int>>(
            new RaiseClientRenewalInvoicesCommand(clientId, TrialServiceId: serviceId, DueAt: dueAt), CancellationToken.None);
}
