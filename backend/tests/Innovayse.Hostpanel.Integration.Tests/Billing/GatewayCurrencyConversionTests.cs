using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// Paying through a gateway that cannot charge the invoice currency (<c>GatewayCurrencyConversion</c>) against Postgres,
/// with the payment plugin replaced by <see cref="FakePaymentPluginResolver"/>: the start locks a quote and asks for the
/// converted amount, the completion records the payment in the invoice currency at the locked rate and never settles a
/// short payment, the method list offers a converting gateway only when the operator allows it, and a stale rate refuses
/// the conversion.
/// </summary>
/// <remarks>
/// Every invoice bills in the base currency, USD (rate fixed at one, so never stale). Each case gets its own charge currency
/// and its plugin accepts only that one, so the currencies the other cases leave in this class's database never take part.
/// A charge currency worth half a dollar makes the rate two: a 10.00 USD invoice is charged 20.00 in it.
/// </remarks>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class GatewayCurrencyConversionTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The module id of the converting gateway.</summary>
    private const string Module = "convert-gateway";

    /// <summary>What one unit of each test charge currency is worth in USD.</summary>
    private const decimal HalfADollar = 0.5m;

    /// <summary>Builds a host whose payment plugins and loaded manifests are the test's.</summary>
    /// <param name="plugin">The converting gateway's plugin.</param>
    /// <returns>The test host.</returns>
    private WebApplicationFactory<Program> BuildHost(FakePaymentPlugin plugin)
    {
        var resolver = new FakePaymentPluginResolver();
        resolver.Register(Module, plugin);
        var registry = new FakePluginRegistry();
        registry.Add(new PluginManifest
        {
            Capabilities = [],
            Id = Module,
            Name = "Convert Gateway",
            Version = "1.0.0",
            Author = "test",
            Description = "test",
            Type = PluginType.Payment,
            Category = "Payment Gateways",
            EntryPoint = "X",
            SdkVersion = "1.0",
        });

        return factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IPaymentPluginResolver>(resolver);
                services.AddSingleton<IPluginRegistry>(registry);
            }));
    }

    /// <summary>Stores the operator's conversion settings, creating a row the seeder has not written yet.</summary>
    /// <param name="host">The host whose database to change.</param>
    /// <param name="modules">The modules allowed to convert, comma-separated.</param>
    /// <param name="maxRateAgeHours">The oldest rate a conversion accepts, in hours.</param>
    /// <returns>A task that completes once the settings are saved.</returns>
    private static async Task ConfigureAsync(WebApplicationFactory<Program> host, string modules, int maxRateAgeHours = 48)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        await SetAsync(context, BillingSettingKeys.GatewayCurrencyConversionModules, modules);
        await SetAsync(context, BillingSettingKeys.GatewayCurrencyConversionMaxRateAgeHours, maxRateAgeHours.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Sets one setting row's value, adding the row when it is missing.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value.</param>
    /// <returns>A task that completes once the row is staged.</returns>
    private static async Task SetAsync(IHostpanelDbContext context, string key, string value)
    {
        var row = await context.Settings.FirstOrDefaultAsync(s => s.Key == key, CancellationToken.None);
        if (row is null)
        {
            context.Settings.Add(Setting.Create(key, value, null));
        }
        else
        {
            row.UpdateValue(value);
        }
    }

    /// <summary>Adds a charge currency worth half a dollar whose rate was last updated <paramref name="age"/> ago.</summary>
    /// <param name="host">The host whose database to seed.</param>
    /// <param name="code">The ISO 4217 alpha code, unique to the calling case.</param>
    /// <param name="numeric">The ISO 4217 numeric code.</param>
    /// <param name="age">How long ago the rate was updated.</param>
    /// <returns>A task that completes once the currency is saved.</returns>
    private static async Task SeedChargeCurrencyAsync(WebApplicationFactory<Program> host, string code, string numeric, TimeSpan age)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
        var currency = await context.Currencies.FirstOrDefaultAsync(c => c.Code == code, CancellationToken.None);
        if (currency is null)
        {
            currency = Currency.Create(code, numeric, string.Empty, " " + code, 2, HalfADollar, isBase: false);
            context.Currencies.Add(currency);
        }

        currency.UpdateRate(HalfADollar, now - age);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Starts a gateway payment through the converting module.</summary>
    /// <param name="client">The payer's authenticated client.</param>
    /// <param name="invoiceId">The invoice to pay.</param>
    /// <returns>The HTTP response.</returns>
    private static Task<HttpResponseMessage> StartAsync(HttpClient client, int invoiceId) =>
        client.PostAsJsonAsync(
            $"/api/me/invoices/{invoiceId}/gateway-payment/start",
            new { module = Module, returnUrl = BillingTestSeeds.AllowedReturnUrl });

    /// <summary>Completes the gateway payment of an invoice.</summary>
    /// <param name="client">The payer's authenticated client.</param>
    /// <param name="invoiceId">The invoice to complete.</param>
    /// <returns>The HTTP response.</returns>
    private static Task<HttpResponseMessage> CompleteAsync(HttpClient client, int invoiceId) =>
        client.PostAsJsonAsync($"/api/me/invoices/{invoiceId}/gateway-payment/complete", new { });

    /// <summary>Registers a payer, raises a 10.00 USD invoice for them and starts a converted session on it.</summary>
    /// <param name="host">The host.</param>
    /// <param name="plugin">The converting gateway's plugin.</param>
    /// <param name="label">A label unique to the calling case.</param>
    /// <returns>The payer's client and the invoice id.</returns>
    private async Task<(HttpClient Client, int InvoiceId)> StartConvertedSessionAsync(
        WebApplicationFactory<Program> host, FakePaymentPlugin plugin, string label)
    {
        var (client, clientId) = await BillingTestSeeds.RegisterClientAsync(factory, host, label);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var invoiceId = await BillingTestSeeds.CreateInvoiceAsync(admin, clientId, 10m);
        var orderId = $"gw-{label}-{Guid.NewGuid():N}";
        plugin.CreatePaymentResult = new(orderId, $"https://pg.example/pay?mdOrder={orderId}");

        var started = await StartAsync(client, invoiceId);
        started.StatusCode.Should().Be(HttpStatusCode.OK);
        return (client, invoiceId);
    }

    /// <summary>The quote locked for an invoice's session.</summary>
    /// <param name="host">The host.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>The quotes of the invoice.</returns>
    private static async Task<List<GatewayChargeQuote>> QuotesOfAsync(WebApplicationFactory<Program> host, int invoiceId)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.GatewayChargeQuotes.AsNoTracking().Where(q => q.InvoiceId == invoiceId).ToListAsync(CancellationToken.None);
    }

    /// <summary>
    /// A gateway that cannot charge USD but is allowed to convert is asked for the converted amount in the currency it
    /// accepts, and the quote of that moment is stored with the session.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StartWithConversionStoresTheQuoteAndAsksForTheConvertedAmount()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "756" }; // CHF only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "CHF", "756", TimeSpan.FromHours(1));

        var (_, invoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-start");

        plugin.LastCreatePaymentInstruction!.AmountMinor.Should().Be(2000); // 10.00 USD at 2 CHF per USD
        plugin.LastCreatePaymentInstruction.Currency.Should().Be("756");
        var quote = (await QuotesOfAsync(host, invoiceId)).Should().ContainSingle().Subject;
        quote.GatewayModuleId.Should().Be(Module);
        quote.InvoiceCurrency.Should().Be("USD");
        quote.InvoiceAmountMinor.Should().Be(1000);
        quote.ChargeCurrency.Should().Be("CHF");
        quote.ChargeCurrencyNumeric.Should().Be("756");
        quote.ChargeAmountMinor.Should().Be(2000);
        quote.Rate.Should().Be(2m);
    }

    /// <summary>
    /// The completion weighs the gateway's amount against the locked quote and records the payment in the invoice currency
    /// at the locked rate, even after the panel's rate moved.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompleteWithQuoteRecordsThePaymentInTheInvoiceCurrencyAtTheLockedRate()
    {
        var reference = $"ref-{Guid.NewGuid():N}";
        var plugin = new FakePaymentPlugin { CurrencyCode = "752" }; // SEK only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "SEK", "752", TimeSpan.FromHours(1));
        var (client, invoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-complete");

        // The panel's rate moves after the session opened: one SEK is now worth a quarter dollar, not half.
        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var sek = await context.Currencies.SingleAsync(c => c.Code == "SEK");
            sek.UpdateRate(0.25m, scope.ServiceProvider.GetRequiredService<IClock>().UtcNow);
            await context.SaveChangesAsync(CancellationToken.None);
        }

        plugin.StatusResult = new(GatewayPaymentState.Paid, reference, "orderStatus:2", AmountMinor: 2000, Currency: "752");

        var response = await CompleteAsync(client, invoiceId);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("state").GetString().Should().Be(nameof(GatewayCompletionState.Paid));

        using var check = host.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId)).Status.Should().Be(InvoiceStatus.Paid);
        var ledger = await db.Transactions.AsNoTracking().Where(t => t.InvoiceId == invoiceId).ToListAsync();
        var entry = ledger.Should().ContainSingle().Subject;
        entry.TransactionId.Should().Be(reference);
        entry.AmountIn.Should().Be(10m); // 20.00 SEK at the locked 2 SEK per USD, not today's 4
    }

    /// <summary>A converted payment short of the quote never settles the invoice, whatever the panel's rate.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnderpaymentAgainstTheQuoteNeverSettles()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "578" }; // NOK only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "NOK", "578", TimeSpan.FromHours(1));
        var (client, invoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-short");

        plugin.StatusResult = new(GatewayPaymentState.Paid, $"ref-{Guid.NewGuid():N}", "orderStatus:2", AmountMinor: 1999, Currency: "578");

        var response = await CompleteAsync(client, invoiceId);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BillingTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.GATEWAY_PAYMENT_MISMATCH);
        using var check = host.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId)).Status.Should().Be(InvoiceStatus.Unpaid);
    }

    /// <summary>
    /// The invoice came to owe more after the quote was locked, and the gateway took the whole quoted charge: the invoice is
    /// not settled, the client is answered <c>GATEWAY_PAYMENT_DUE_CHANGED</c>, the money is kept on the ledger under the
    /// payment's reference (credited or held, never on the invoice), and a second completion records nothing again.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AmountDueRoseAfterTheQuote_KeepsTheMoneyOffTheInvoiceAndSaysSo()
    {
        var reference = $"ref-{Guid.NewGuid():N}";
        var plugin = new FakePaymentPlugin { CurrencyCode = "946" }; // RON only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "RON", "946", TimeSpan.FromHours(1));
        var (client, invoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-due-rose");
        await ChangeInvoiceAsync(host, invoiceId, invoice => invoice.AddItem("Extra", unitPrice: 5m, quantity: 1));
        plugin.StatusResult = new(GatewayPaymentState.Paid, reference, "orderStatus:2", AmountMinor: 2000, Currency: "946");

        var first = await CompleteAsync(client, invoiceId);
        var second = await CompleteAsync(client, invoiceId);

        first.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BillingTestSeeds.CodeOfAsync(first)).Should().Be(HostpanelErrorCodes.GATEWAY_PAYMENT_DUE_CHANGED);
        (await BillingTestSeeds.CodeOfAsync(second)).Should().Be(HostpanelErrorCodes.GATEWAY_PAYMENT_DUE_CHANGED);
        using var check = host.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var invoiceRow = await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        invoiceRow.Status.Should().Be(InvoiceStatus.Unpaid);
        (await db.Transactions.AsNoTracking().Where(t => t.InvoiceId == invoiceId).Where(Transaction.MovedMoneyFilter).ToListAsync()).Should().BeEmpty();
        var kept = (await db.Transactions.AsNoTracking()
                .Where(t => t.TransactionId == reference && t.PaymentMethod == Module).ToListAsync())
            .Should().ContainSingle().Subject;
        kept.InvoiceId.Should().BeNull();
        kept.AmountIn.Should().Be(10m); // the whole quoted charge, at the locked rate
    }

    /// <summary>
    /// The invoice came to owe less after the quote was locked (a part payment was recorded): the quoted charge settles it
    /// and the part beyond what was due goes to the client's balance.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AmountDueFellAfterTheQuote_SettlesAndCreditsTheRest()
    {
        var reference = $"ref-{Guid.NewGuid():N}";
        var plugin = new FakePaymentPlugin { CurrencyCode = "975" }; // BGN only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "BGN", "975", TimeSpan.FromHours(1));
        var (client, invoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-due-fell");
        await ChangeInvoiceAsync(
            host,
            invoiceId,
            invoice => invoice.AddPayment(DateTimeOffset.UtcNow, "Manual", $"manual-{Guid.NewGuid():N}", 4m, 0m, null, TransactionSource.Manual));
        plugin.StatusResult = new(GatewayPaymentState.Paid, reference, "orderStatus:2", AmountMinor: 2000, Currency: "975");

        var response = await CompleteAsync(client, invoiceId);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var check = host.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId)).Status.Should().Be(InvoiceStatus.Paid);
        var rows = await db.Transactions.AsNoTracking().Where(t => t.InvoiceId == invoiceId).ToListAsync();
        rows.Should().ContainSingle(t => t.TransactionId == reference && t.MovesMoney).Which.AmountIn.Should().Be(6m);
        rows.Should().ContainSingle(t => t.CreditMovement == CreditMovementType.PaymentSurplus)
            .Which.CreditChange.Should().Be(4m);
    }

    /// <summary>Changes an invoice outside the payment flow, as staff editing it would, and saves it.</summary>
    /// <param name="host">The host.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="change">What to do to it.</param>
    /// <returns>A task that completes once saved.</returns>
    private static async Task ChangeInvoiceAsync(WebApplicationFactory<Program> host, int invoiceId, Action<Invoice> change)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var invoice = await context.Invoices.Include(i => i.Items).Include(i => i.Transactions)
            .SingleAsync(i => i.Id == invoiceId);
        change(invoice);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// A plugin that answers a retry of the same invoice with the order it registered before reuses the quote already locked
    /// for it: the start succeeds, one quote stays and the session is not cancelled as abandoned.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RetryAnsweredWithTheSameOrder_ReusesTheLockedQuote()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "191" }; // HRK only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "HRK", "191", TimeSpan.FromHours(1));
        var (client, invoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-retry-same");

        // A retry is only possible once the first session is over: while the gateway still reports it live, the start is refused.
        plugin.StatusResult = new(GatewayPaymentState.Declined, null, "orderStatus:4");

        var again = await StartAsync(client, invoiceId);

        again.StatusCode.Should().Be(HttpStatusCode.OK);
        var quote = (await QuotesOfAsync(host, invoiceId)).Should().ContainSingle().Subject;
        using var check = host.Services.CreateScope();
        (await check.ServiceProvider.GetRequiredService<IHostpanelDbContext>().Invoices.AsNoTracking()
                .SingleAsync(i => i.Id == invoiceId)).GatewayOrderId.Should().Be(quote.GatewayOrderId);
    }

    /// <summary>
    /// A plugin that answers another invoice with an order already quoted for the first is refused with a clear code, and
    /// the first invoice's quote is left as it was.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task OrderAlreadyQuotedForAnotherInvoice_IsRefused()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "934" }; // TMT only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "TMT", "934", TimeSpan.FromHours(1));
        var (client, firstInvoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-reuse-other");
        var reusedOrderId = (await QuotesOfAsync(host, firstInvoiceId)).Single().GatewayOrderId;
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var clientId = await ClientOfAsync(host, firstInvoiceId);
        var secondInvoiceId = await BillingTestSeeds.CreateInvoiceAsync(admin, clientId, 10m);
        plugin.CreatePaymentResult = new(reusedOrderId, $"https://pg.example/pay?mdOrder={reusedOrderId}");

        var response = await StartAsync(client, secondInvoiceId);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BillingTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.GATEWAY_ORDER_ID_REUSED);
        (await QuotesOfAsync(host, secondInvoiceId)).Should().BeEmpty();
        (await QuotesOfAsync(host, firstInvoiceId)).Should().ContainSingle();
    }

    /// <summary>The client an invoice belongs to.</summary>
    /// <param name="host">The host.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>The client id.</returns>
    private static async Task<int> ClientOfAsync(WebApplicationFactory<Program> host, int invoiceId)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().Invoices.AsNoTracking()
            .Where(i => i.Id == invoiceId).Select(i => i.ClientId).SingleAsync(CancellationToken.None);
    }

    /// <summary>The quoted amount reported in a currency other than the quoted one does not settle the invoice.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TheQuotedAmountInAnotherCurrencyNeverSettles()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "208" }; // DKK only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "DKK", "208", TimeSpan.FromHours(1));
        var (client, invoiceId) = await StartConvertedSessionAsync(host, plugin, "conv-wrong-currency");

        plugin.StatusResult = new(GatewayPaymentState.Paid, $"ref-{Guid.NewGuid():N}", "orderStatus:2", AmountMinor: 2000, Currency: "840");

        var response = await CompleteAsync(client, invoiceId);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BillingTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.GATEWAY_PAYMENT_MISMATCH);
        using var check = host.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        (await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId)).Status.Should().Be(InvoiceStatus.Unpaid);
    }

    /// <summary>
    /// The method list offers a gateway that cannot charge the payer's currency only while the operator allows it to
    /// convert, and then names the currency and rate it charges at.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TheMethodListOffersAConvertingGatewayOnlyWhenTheModuleIsAllowed()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "985" }; // PLN only
        var host = BuildHost(plugin);
        await SeedChargeCurrencyAsync(host, "PLN", "985", TimeSpan.FromHours(1));

        // Anonymous caller bills in the base currency, USD.
        await ConfigureAsync(host, string.Empty);
        var refused = await host.CreateClient().GetFromJsonAsync<List<AvailablePaymentMethodDto>>("/api/payment-methods");
        refused!.Should().NotContain(m => m.Module == Module);

        await ConfigureAsync(host, Module);
        var allowed = await host.CreateClient().GetFromJsonAsync<List<AvailablePaymentMethodDto>>("/api/payment-methods");
        var method = allowed!.Should().ContainSingle(m => m.Module == Module).Subject;
        method.Conversion.Should().NotBeNull();
        method.Conversion!.Currency.Should().Be("PLN");
        method.Conversion.Rate.Should().Be(2m);
    }

    /// <summary>
    /// A charge currency whose rate is older than the default limit refuses the conversion: the gateway is not listed and
    /// the start is refused before the gateway is called, with no quote written.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AStaleRateRefusesTheConversion()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "203" }; // CZK only
        var host = BuildHost(plugin);
        await ConfigureAsync(host, Module);
        await SeedChargeCurrencyAsync(host, "CZK", "203", TimeSpan.FromHours(100));

        var listed = await host.CreateClient().GetFromJsonAsync<List<AvailablePaymentMethodDto>>("/api/payment-methods");
        listed!.Should().NotContain(m => m.Module == Module);

        var (client, clientId) = await BillingTestSeeds.RegisterClientAsync(factory, host, "conv-stale");
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var invoiceId = await BillingTestSeeds.CreateInvoiceAsync(admin, clientId, 10m);

        var response = await StartAsync(client, invoiceId);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BillingTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.GATEWAY_CURRENCY_MISMATCH);
        plugin.CreatePaymentCallCount.Should().Be(0);
        (await QuotesOfAsync(host, invoiceId)).Should().BeEmpty();
    }

    /// <summary>The operator's limit decides what is stale: a three-hour-old rate converts under 48 hours, not under one.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TheConfiguredMaximumAgeDecidesWhatIsStale()
    {
        var plugin = new FakePaymentPlugin { CurrencyCode = "348" }; // HUF only
        var host = BuildHost(plugin);
        await SeedChargeCurrencyAsync(host, "HUF", "348", TimeSpan.FromHours(3));

        await ConfigureAsync(host, Module, maxRateAgeHours: 1);
        var strict = await host.CreateClient().GetFromJsonAsync<List<AvailablePaymentMethodDto>>("/api/payment-methods");
        strict!.Should().NotContain(m => m.Module == Module);

        await ConfigureAsync(host, Module, maxRateAgeHours: 48);
        var lenient = await host.CreateClient().GetFromJsonAsync<List<AvailablePaymentMethodDto>>("/api/payment-methods");
        lenient!.Should().Contain(m => m.Module == Module);
    }
}
