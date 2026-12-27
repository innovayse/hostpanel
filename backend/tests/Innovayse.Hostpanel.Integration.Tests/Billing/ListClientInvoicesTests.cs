using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// <c>GET /api/billing/client/{clientId}</c> against Postgres: the staff-facing, paginated list
/// of one client's own invoices.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ListClientInvoicesTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>An admin lists a client's invoices and finds the one just created for them.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListByClientIncludesTheClientsOwnInvoice()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);
        var invoiceId = await BillingTestSeeds.CreateInvoiceAsync(admin, clientId, 7m);

        var response = await admin.GetAsync($"/api/billing/client/{clientId}?page=1&pageSize=100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("id").GetInt32()).Should().Contain(invoiceId);
    }

    /// <summary>A client with no invoices lists an empty page, not an error.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListByClientWithNoInvoicesReturnsAnEmptyPage()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);

        var response = await admin.GetAsync($"/api/billing/client/{clientId}?page=1&pageSize=100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("items").GetArrayLength().Should().Be(0);
    }

    /// <summary>Listing a client's invoices is not for anonymous callers.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListByClientRefusesAnonymous()
    {
        var response = await factory.CreateClient().GetAsync("/api/billing/client/1");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>The list holds only the client's own invoices, whatever else exists.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListByClientLeavesOutOtherClientsInvoicesAsync()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);
        var otherClientId = await BillingTestSeeds.SeedClientAsync(factory);
        var mine = await InvoiceListTestSeeds.SeedAsync(factory, clientId);
        await InvoiceListTestSeeds.SeedAsync(factory, otherClientId);

        var page = await PagedListReads.PageAsync(admin, $"/api/billing/client/{clientId}?page=1&pageSize=100");

        PagedListReads.IdsOf(page).Should().Equal(mine);
    }

    /// <summary>The search matches the payment method and the id, and a literal percent sign or underscore matches itself.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SearchMatchesThePaymentMethodAndTheIdLiterallyAsync()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);
        var token = PagedListReads.UniqueToken();
        var literal = await InvoiceListTestSeeds.SeedAsync(factory, clientId, paymentMethod: $"a%b_{token}");
        var lookalike = await InvoiceListTestSeeds.SeedAsync(factory, clientId, paymentMethod: $"aXbY{token}");

        var byMethod = await PagedListReads.PageAsync(
            admin, $"/api/billing/client/{clientId}?page=1&pageSize=100&search={Uri.EscapeDataString($"A%B_{token}")}");
        var byId = await PagedListReads.PageAsync(admin, $"/api/billing/client/{clientId}?page=1&pageSize=100&search={lookalike}");

        PagedListReads.IdsOf(byMethod).Should().Equal(literal);
        PagedListReads.IdsOf(byId).Should().Contain(lookalike).And.NotContain(literal);
    }

    /// <summary>The status filter keeps only that status.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StatusFilterKeepsOnlyThatStatusAsync()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);
        await InvoiceListTestSeeds.SeedAsync(factory, clientId);
        var draft = await InvoiceListTestSeeds.SeedAsync(factory, clientId, isDraft: true);

        var page = await PagedListReads.PageAsync(admin, $"/api/billing/client/{clientId}?page=1&pageSize=100&status=Draft");

        PagedListReads.IdsOf(page).Should().Equal(draft);
    }

    /// <summary>The period keeps the whole last day, up to its last second, and leaves the neighbouring days out.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PeriodIncludesTheWholeLastDayAsync()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);
        await InvoiceListTestSeeds.SeedAsync(factory, clientId, new DateTimeOffset(2020, 3, 9, 23, 59, 59, TimeSpan.Zero));
        var firstInstant = await InvoiceListTestSeeds.SeedAsync(factory, clientId, new DateTimeOffset(2020, 3, 10, 0, 0, 0, TimeSpan.Zero));
        var lastInstant = await InvoiceListTestSeeds.SeedAsync(factory, clientId, new DateTimeOffset(2020, 3, 10, 23, 59, 59, TimeSpan.Zero));
        await InvoiceListTestSeeds.SeedAsync(factory, clientId, new DateTimeOffset(2020, 3, 11, 0, 0, 0, TimeSpan.Zero));

        var page = await PagedListReads.PageAsync(
            admin, $"/api/billing/client/{clientId}?page=1&pageSize=100&from=2020-03-10&to=2020-03-10");

        PagedListReads.IdsOf(page).Should().BeEquivalentTo([firstInstant, lastInstant]);
    }

    /// <summary>A page holds the newest invoices first and the total counts every match.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PagingSlicesTheNewestFirstOrderAsync()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);
        var oldest = await InvoiceListTestSeeds.SeedAsync(factory, clientId, new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var middle = await InvoiceListTestSeeds.SeedAsync(factory, clientId, new DateTimeOffset(2021, 1, 2, 0, 0, 0, TimeSpan.Zero));
        var newest = await InvoiceListTestSeeds.SeedAsync(factory, clientId, new DateTimeOffset(2021, 1, 3, 0, 0, 0, TimeSpan.Zero));

        var first = await PagedListReads.PageAsync(admin, $"/api/billing/client/{clientId}?page=1&pageSize=2");
        var second = await PagedListReads.PageAsync(admin, $"/api/billing/client/{clientId}?page=2&pageSize=2");

        PagedListReads.IdsOf(first).Should().Equal(newest, middle);
        PagedListReads.IdsOf(second).Should().Equal(oldest);
        first.GetProperty("totalCount").GetInt32().Should().Be(3);
    }

    /// <summary>A value out of range is refused with 400 and names the field, never clamped.</summary>
    /// <param name="queryString">The query string sent.</param>
    /// <param name="field">The field the refusal must name, in lower case.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("page=0&pageSize=20", "page")]
    [InlineData("page=1&pageSize=101", "pagesize")]
    [InlineData("page=1&pageSize=20&status=99", "status")]
    [InlineData("page=1&pageSize=20&from=2020-03-11&to=2020-03-10", "to")]
    public async Task OutOfRangeValueIsRefusedNamingTheFieldAsync(string queryString, string field)
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);

        var response = await admin.GetAsync($"/api/billing/client/1?{queryString}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await PagedListReads.RefusedFieldsAsync(response)).Should().Contain(field);
    }

    /// <summary>
    /// An invoice awaiting a bank transfer shows it as its method in the list, the search by method finds it, and the
    /// detail keeps the recorded method apart so an edit never stores the shown one.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListByClientShowsAnAwaitedBankTransferAsTheMethodAsync()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var clientId = await BillingTestSeeds.SeedClientAsync(factory);
        var invoiceId = await BillingTestSeeds.CreateInvoiceAsync(admin, clientId, 7m);
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var invoice = await context.Invoices.Include(i => i.Items).Include(i => i.Transactions).SingleAsync(i => i.Id == invoiceId);
            invoice.RequestBankTransfer(TestMoments.Seeded);
            await context.SaveChangesAsync(CancellationToken.None);
        }

        var page = await PagedListReads.PageAsync(admin, $"/api/billing/client/{clientId}?page=1&pageSize=100&search=bank");
        var response = await admin.GetAsync($"/api/billing/{invoiceId}");

        PagedListReads.IdsOf(page).Should().Equal(invoiceId);
        using var list = JsonDocument.Parse(await admin.GetStringAsync($"/api/billing/client/{clientId}?page=1&pageSize=100"));
        list.RootElement.GetProperty("items")[0].GetProperty("paymentMethod").GetString().Should().Be(PaymentMethodNames.BankTransfer);
        using var detail = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var payment = detail.RootElement.GetProperty("payment");
        payment.GetProperty("method").GetString().Should().Be(PaymentMethodNames.BankTransfer);
        payment.GetProperty("recordedMethod").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
