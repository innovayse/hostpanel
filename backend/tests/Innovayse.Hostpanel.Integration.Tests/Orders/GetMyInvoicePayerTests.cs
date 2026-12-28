using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Shared.Constants;

namespace Innovayse.Hostpanel.Integration.Tests.Orders;

/// <summary><c>GET /api/me/invoices/{id}/payer</c> against Postgres: who pays for the order behind a client's own invoice.</summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class GetMyInvoicePayerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The owner reads the order behind their invoice, with a null payer when the order records none.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetPayer_ForAnOrderWithoutAPayer_AnswersTheOrderAndNoPayerAsync()
    {
        var (owner, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-get-old");
        var seeded = await OrdersTestSeeds.SeedOrderWithInvoiceForClientAsync(factory, ownerClientId);

        var response = await owner.GetAsync($"/api/me/invoices/{seeded.InvoiceId}/payer");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("orderId").GetInt32().Should().Be(seeded.OrderId);
        body.GetProperty("orderNumber").GetString().Should().NotBeNullOrWhiteSpace();
        body.GetProperty("payer").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>An invoice no order was placed for answers 200 with nothing in it.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetPayer_ForAnInvoiceWithoutAnOrder_AnswersNullsAsync()
    {
        var (owner, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-get-no-order");
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var invoiceId = await BillingTestSeeds.CreateInvoiceAsync(admin, ownerClientId, 10m);

        var response = await owner.GetAsync($"/api/me/invoices/{invoiceId}/payer");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("orderId").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("orderNumber").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("payer").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>A stranger's invoice answers 404 <c>INVOICE_NOT_FOUND</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetPayer_OfAStrangersInvoice_Returns404Async()
    {
        var (_, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-get-owner");
        var (stranger, _) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-get-stranger");
        var seeded = await OrdersTestSeeds.SeedOrderWithInvoiceForClientAsync(factory, ownerClientId);

        var response = await stranger.GetAsync($"/api/me/invoices/{seeded.InvoiceId}/payer");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.INVOICE_NOT_FOUND);
    }

    /// <summary>An unauthenticated caller is refused with 401.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetPayer_WithoutToken_Returns401Async()
    {
        var response = await factory.CreateClient().GetAsync("/api/me/invoices/1/payer");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>A non-positive id is refused by the validator with 400 <c>VALIDATION_ERROR</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetPayer_WithNonPositiveId_Returns400ValidationErrorAsync()
    {
        var (owner, _) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-get-zero");

        var response = await owner.GetAsync("/api/me/invoices/0/payer");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await OrdersTestSeeds.AssertCodeAsync(response, SharedErrorCodes.ValidationError);
    }
}
