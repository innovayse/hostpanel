using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Orders;

/// <summary><c>PUT /api/me/invoices/{id}/payer</c> against Postgres: a client corrects who pays for the order behind their invoice.</summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class UpdateMyInvoicePayerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>
    /// The owner names a payer, reads it back with the phone number in E.164 form, and the activity log line names no person.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdatePayer_StoresThePayerAndLogsNoPersonalDataAsync()
    {
        var (owner, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-put-owner");
        var seeded = await OrdersTestSeeds.SeedOrderWithInvoiceForClientAsync(factory, ownerClientId);

        var response = await owner.PutAsJsonAsync(
            $"/api/me/invoices/{seeded.InvoiceId}/payer",
            new { payer = ContactPersonTestBodies.Person("Grace", "+374 10 123456") });

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var read = await owner.GetFromJsonAsync<JsonElement>($"/api/me/invoices/{seeded.InvoiceId}/payer");
        ContactPersonTestBodies.Read(read.GetProperty("payer"))
            .Should().Be(("Grace", "Tester", "+37410123456", "grace@example.com"));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var number = await db.Orders.AsNoTracking().Where(o => o.Id == seeded.OrderId).Select(o => o.OrderNumber).SingleAsync();
        var lines = await db.ActivityLogs.AsNoTracking()
            .Where(l => l.ClientId == ownerClientId && l.Description.StartsWith("Changed Order Payer"))
            .Select(l => l.Description)
            .ToListAsync();
        lines.Should().ContainSingle().Which.Should().Be($"Changed Order Payer - Order ID: {seeded.OrderId}, Order: {number}");
    }

    /// <summary>A stranger gets 404 <c>INVOICE_NOT_FOUND</c> and the order keeps no payer.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdatePayer_OfAStrangersInvoice_Returns404AndWritesNothingAsync()
    {
        var (_, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-put-victim");
        var (stranger, _) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-put-stranger");
        var seeded = await OrdersTestSeeds.SeedOrderWithInvoiceForClientAsync(factory, ownerClientId);

        var response = await stranger.PutAsJsonAsync(
            $"/api/me/invoices/{seeded.InvoiceId}/payer", new { payer = ContactPersonTestBodies.Person("Grace") });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.INVOICE_NOT_FOUND);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == seeded.OrderId)).PayerFirstName.Should().BeNull();
    }

    /// <summary>An invoice no order was placed for has nowhere to keep a payer: 404 <c>ORDER_NOT_FOUND</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdatePayer_ForAnInvoiceWithoutAnOrder_Returns404OrderNotFoundAsync()
    {
        var (owner, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-put-no-order");
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var invoiceId = await BillingTestSeeds.CreateInvoiceAsync(admin, ownerClientId, 10m);

        var response = await owner.PutAsJsonAsync(
            $"/api/me/invoices/{invoiceId}/payer", new { payer = ContactPersonTestBodies.Person("Grace") });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.ORDER_NOT_FOUND);
    }

    /// <summary>An unauthenticated caller is refused with 401.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdatePayer_WithoutToken_Returns401Async()
    {
        var response = await factory.CreateClient()
            .PutAsJsonAsync("/api/me/invoices/1/payer", new { payer = ContactPersonTestBodies.Person("Grace") });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>A missing payer, a refused detail and a non-positive id answer 400, naming the field.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdatePayer_WithAnInvalidRequest_Returns400NamingTheFieldAsync()
    {
        var (owner, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-put-invalid");
        var seeded = await OrdersTestSeeds.SeedOrderWithInvoiceForClientAsync(factory, ownerClientId);

        var noPayer = await owner.PutAsJsonAsync($"/api/me/invoices/{seeded.InvoiceId}/payer", new { });
        var badPhone = await owner.PutAsJsonAsync(
            $"/api/me/invoices/{seeded.InvoiceId}/payer", new { payer = ContactPersonTestBodies.Person("Grace", "010123456") });
        var zeroId = await owner.PutAsJsonAsync(
            "/api/me/invoices/0/payer", new { payer = ContactPersonTestBodies.Person("Grace") });

        noPayer.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ContactPersonTestBodies.ErrorFieldsAsync(noPayer)).Should().Contain("payer");
        badPhone.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ContactPersonTestBodies.ErrorFieldsAsync(badPhone)).Should().Contain("payer.phone");
        zeroId.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await OrdersTestSeeds.AssertCodeAsync(zeroId, SharedErrorCodes.ValidationError);
    }

    /// <summary>A user of the account who may only see its invoices cannot change the payer, and nothing is written.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UpdatePayer_ByAUserWithoutPlaceNewOrders_Returns403Async()
    {
        var (_, ownerClientId) = await BillingTestSeeds.RegisterClientAsync(factory, null, "payer-put-denied-owner");
        var seeded = await OrdersTestSeeds.SeedOrderWithInvoiceForClientAsync(factory, ownerClientId);
        var user = await ClientsTestSeeds.LinkedToAsync(
            factory, "payer-put-denied", ownerClientId, ClientPermission.ViewPayInvoices);

        var response = await user.PutAsJsonAsync(
            $"/api/me/invoices/{seeded.InvoiceId}/payer", new { payer = ContactPersonTestBodies.Person("Grace") });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await ClientsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.CLIENT_PERMISSION_DENIED);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == seeded.OrderId)).PayerFirstName.Should().BeNull();
    }
}
