using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Billing.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// Giving money back on an invoice that charges for a plugin's offer: what happens while the plugin cannot be asked, the
/// account credit note that is refused, and what staff read on a delivery that waits.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PluginOfferRefundTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The price of the offer.</summary>
    private const decimal Price = 10m;

    /// <summary>An installed plugin that cannot be asked refuses the refund; an uninstalled one does not.</summary>
    /// <param name="installed">Whether the owner is installed.</param>
    /// <param name="expected">The status of the refund.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(true, HttpStatusCode.BadGateway)]
    [InlineData(false, HttpStatusCode.NoContent)]
    public async Task Refund_WhileTheOwnerDoesNotResolve(bool installed, HttpStatusCode expected)
    {
        using var host = Host(installed);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var (invoiceId, _) = await PaidOfferInvoiceAsync(host);

        var response = await admin.PostAsJsonAsync($"/api/billing/{invoiceId}/refund", new
        {
            amount = Price,
            refundType = nameof(RefundType.Manual),
            gateway = PaymentMethodNames.BankTransfer,
            refundTransactionId = $"refund-{Guid.NewGuid():N}",
        });

        response.StatusCode.Should().Be(expected);
        if (installed)
        {
            (await BillingTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.REFUND_ADVICE_UNAVAILABLE);
        }
    }

    /// <summary>An account credit note is refused and nothing is recorded; the invoice says it holds an offer.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AccountCreditNote_IsRefused()
    {
        using var host = Host(installed: true);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var (invoiceId, _) = await PaidOfferInvoiceAsync(host);

        var response = await CreditNoteTestSeeds.IssueAsync(admin, invoiceId, Price);
        var invoice = await admin.GetFromJsonAsync<JsonElement>($"/api/billing/{invoiceId}");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await BillingTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.CREDIT_NOTE_OFFER_REFUND_ONLY);
        (await CreditNoteTestSeeds.NotesOfAsync(host, invoiceId)).Should().BeEmpty();
        invoice.GetProperty("hasOfferLines").GetBoolean().Should().BeTrue();
    }

    /// <summary>The record of a plugin that cannot be told says why it waits.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task FulfilmentTab_SaysWhyARecordWaits()
    {
        using var host = Host(installed: true);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var (invoiceId, owner) = await PaidOfferInvoiceAsync(host);
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.FulfilmentRecords.AnyAsync(r => r.InvoiceId == invoiceId))
            {
                db.FulfilmentRecords.Add(FulfilmentRecord.Create(invoiceId, owner, FulfilmentKind.Paid, TestMoments.Seeded));
                await db.SaveChangesAsync(CancellationToken.None);
            }
        }

        var records = await admin.GetFromJsonAsync<JsonElement>($"/api/billing/{invoiceId}/fulfilment");

        records.EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("waitingReason").GetString().Should().NotBeNullOrWhiteSpace();
    }

    /// <summary>A host where no fulfilment plugin resolves and every offer owner takes fulfilment.</summary>
    /// <param name="installed">Whether the owners are installed.</param>
    /// <returns>The host; the caller disposes it.</returns>
    private WebApplicationFactory<Program> Host(bool installed) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IFulfilmentPluginResolver>();
            services.AddSingleton<IFulfilmentPluginResolver>(new FakeFulfilmentPluginResolver());
            services.RemoveAll<IPluginOfferGate>();
            services.AddSingleton<IPluginOfferGate>(new FakePluginOfferGate { TakesFulfilment = true, Installed = installed });
        }));

    /// <summary>Seeds an offer of a plugin and a paid invoice charging for it.</summary>
    /// <param name="host">The host whose database is seeded.</param>
    /// <returns>The invoice id and the owner plugin id.</returns>
    private static async Task<(int InvoiceId, string Owner)> PaidOfferInvoiceAsync(WebApplicationFactory<Program> host)
    {
        var clientId = await BillingTestSeeds.SeedClientAsync(host);
        var owner = $"seller-{Guid.NewGuid():N}";
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var group = ProductGroup.Create($"offers-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync(CancellationToken.None);
        var product = Product.Create(group.Id, "Pack", null, null, null, null, ProductType.Digital, Price, 0m, TestMoments.Seeded);
        product.OfferAsPluginSale(owner, "pack");
        db.Products.Add(product);
        await db.SaveChangesAsync(CancellationToken.None);

        var now = TestMoments.Seeded;
        var invoice = Invoice.Create(clientId, now.AddDays(1), "USD", now);
        invoice.AddItem("Pack", Price, 1, null, new ProductSnapshot(product.Id, BillingCycle.Monthly, true, null, null, IsOneTime: true));
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(CancellationToken.None);
        db.Transactions.Add(invoice.AddPayment(
            now, PaymentMethodNames.Manual, $"pay-{Guid.NewGuid():N}", Price, 0m, null, TransactionSource.Manual));
        await db.SaveChangesAsync(CancellationToken.None);
        return (invoice.Id, owner);
    }
}
