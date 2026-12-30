using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// A gateway refund that a plugin with <see cref="IPaymentRefundStatePlugin"/> answers as pending: it is held as a
/// <see cref="PendingGatewayRefund"/> that reserves its amount, and it is recorded on the invoice and the ledger only
/// once the plugin says it was paid out, exactly once. A plugin without the capability refunds as before
/// (<see cref="RefundInvoicePaymentTests"/>).
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PendingGatewayRefundTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The hosted gateway module the invoices in these tests were paid through.</summary>
    private const string HostedGateway = "bank-gateway";

    /// <summary>A pending answer records no refund yet, keeps a pending record with the claim link and releases the claim.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PendingRefund_IsHeldAndNotRecorded()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);

        (await RefundAsync(host, invoiceId, 10m)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var (invoice, pending) = await ReadAsync(host, invoiceId);
        invoice.AmountRefunded.Should().Be(0m);
        invoice.Status.Should().Be(InvoiceStatus.Paid);
        invoice.PendingRefundId.Should().BeNull();
        pending.Should().ContainSingle().Which.Should().Match<PendingGatewayRefund>(p =>
            p.Status == PendingGatewayRefundStatus.Pending
            && p.Amount == 10m
            && p.ClaimUrl != null
            && p.GatewayReference == plugin.LastReference);
    }

    /// <summary>The pending amount is reserved: a second refund may take only what is left beside it.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PendingRefund_ReservesItsAmount()
    {
        var (host, _) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        (await RefundAsync(host, invoiceId, 60m)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var tooMuch = await RefundAsync(host, invoiceId, 50m);
        var rest = await RefundAsync(host, invoiceId, 40m);

        tooMuch.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BillingTestSeeds.CodeOfAsync(tooMuch)).Should().Be(HostpanelErrorCodes.INVOICE_REFUND_EXCEEDS_PAID);
        rest.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var (_, pending) = await ReadAsync(host, invoiceId);
        pending.Should().HaveCount(2).And.OnlyContain(p => p.IsPending);
    }

    /// <summary>
    /// The pending amount is held out of credit notes too: a note may cover only what the reservation leaves, so the same
    /// money is never given back both as a refund and as credit.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PendingRefund_IsHeldOutOfCreditNotes()
    {
        var (host, _) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        (await RefundAsync(host, invoiceId, 60m)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);

        var tooMuch = await CreditNoteTestSeeds.IssueAsync(admin, invoiceId, 40.01m);
        var gatewayTooMuch = await CreditNoteTestSeeds.IssueAsync(admin, invoiceId, 40.01m, nameof(CreditNoteMethod.GatewayRefund));

        tooMuch.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BillingTestSeeds.CodeOfAsync(tooMuch)).Should().Be(HostpanelErrorCodes.CREDIT_NOTE_EXCEEDS_CREDITABLE);
        gatewayTooMuch.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await BillingTestSeeds.CodeOfAsync(gatewayTooMuch)).Should().Be(HostpanelErrorCodes.CREDIT_NOTE_EXCEEDS_CREDITABLE);
        var (invoice, _) = await ReadAsync(host, invoiceId);
        invoice.CreditNotedAmount.Should().Be(0m);
    }

    /// <summary>Once paid out, the refund is recorded on the invoice once, however often the settler runs.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompletedRefund_IsRecordedOnce()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        var (_, before) = await ReadAsync(host, invoiceId);
        plugin.Settle(before.Single().GatewayReference);

        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.Completed);
        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.Completed);

        var (invoice, pending) = await ReadAsync(host, invoiceId);
        invoice.AmountRefunded.Should().Be(10m);
        invoice.Status.Should().Be(InvoiceStatus.PartiallyRefunded);
        invoice.Transactions.Where(t => t.Type == InvoiceTransactionType.Refund).Should().ContainSingle()
            .Which.TransactionId.Should().Be(before.Single().GatewayReference);
        pending.Single().Status.Should().Be(PendingGatewayRefundStatus.Completed);
        plugin.StartedRefunds.Should().Be(1);
    }

    /// <summary>A refund the gateway ended without paying out releases its reservation and records nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task FailedRefund_ReleasesItsAmount()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 100m);
        var (_, before) = await ReadAsync(host, invoiceId);
        plugin.Expire(before.Single().GatewayReference);

        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.Failed);

        var (invoice, _) = await ReadAsync(host, invoiceId);
        invoice.AmountRefunded.Should().Be(0m);
        (await RefundAsync(host, invoiceId, 100m)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>
    /// A credit note whose refund the gateway pays out later is issued at once under that refund, not an earlier one, waits
    /// without being voidable, and is applied when the refund is paid out.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreditNote_OfAPendingRefund_IsAppliedOncePaidOut()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        plugin.Settle(plugin.LastReference!);
        await SettleAsync(host, (await ReadAsync(host, invoiceId)).Pending.Single().Id);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);

        var noteId = await CreditNoteTestSeeds.IssueOkAsync(admin, invoiceId, 40m, nameof(CreditNoteMethod.GatewayRefund));

        var waiting = await CreditNoteTestSeeds.NoteAsync(host, noteId);
        waiting.Status.Should().Be(CreditNoteStatus.Issued);
        waiting.RefundReference.Should().Be(plugin.LastReference);
        var pending = (await ReadAsync(host, invoiceId)).Pending[^1];
        pending.CreditNoteNumber.Should().Be(waiting.Number);
        var voided = await admin.PostAsJsonAsync($"/api/billing/credit-notes/{noteId}/void", new { reason = "Mistake" });
        (await BillingTestSeeds.CodeOfAsync(voided)).Should().Be(HostpanelErrorCodes.CREDIT_NOTE_REFUND_NOT_VOIDABLE);

        plugin.Settle(plugin.LastReference!);
        (await SettleAsync(host, pending.Id)).Should().Be(PendingGatewayRefundStatus.Completed);

        var applied = await CreditNoteTestSeeds.NoteAsync(host, noteId);
        applied.Status.Should().Be(CreditNoteStatus.Applied);
        applied.AppliedAt.Should().NotBeNull();
        applied.RefundReference.Should().Be(plugin.LastReference);
        (await ReadAsync(host, invoiceId)).Invoice.AmountRefunded.Should().Be(50m);
    }

    /// <summary>A credit note whose refund ends without a payout is voided with it, and its amount can be refunded again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CreditNote_OfAPendingRefundThatFails_IsVoided()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var noteId = await CreditNoteTestSeeds.IssueOkAsync(admin, invoiceId, 100m, nameof(CreditNoteMethod.GatewayRefund));
        plugin.Expire(plugin.LastReference!);

        (await SettleAsync(host, (await ReadAsync(host, invoiceId)).Pending.Single().Id)).Should().Be(PendingGatewayRefundStatus.Failed);

        var note = await CreditNoteTestSeeds.NoteAsync(host, noteId);
        note.Status.Should().Be(CreditNoteStatus.Voided);
        note.AppliedAt.Should().BeNull();
        note.VoidReason.Should().Be(CreditNote.UnpaidRefundReason);
        (await RefundAsync(host, invoiceId, 100m)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>A plugin that cannot be reached leaves the refund pending for the next check.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnreachablePlugin_LeavesTheRefundPending()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        var (_, before) = await ReadAsync(host, invoiceId);
        plugin.Unreachable = true;

        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.Pending);

        // The check is stamped all the same, so the scheduled pass moves on to other refunds.
        var (_, after) = await ReadAsync(host, invoiceId);
        after.Single().CheckedAt.Should().NotBeNull();
    }

    /// <summary>
    /// A paid-out refund the invoice refuses for good (here the invoice was refunded in full another way meanwhile) is not
    /// retried silently: it moves to NeedsAttention with the reason, keeps its amount reserved, is never asked about again
    /// and shows on the admin invoice read.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompletedRefund_TheInvoiceRefuses_NeedsAttention()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        var (_, before) = await ReadAsync(host, invoiceId);
        await RefundInFullManuallyAsync(host, invoiceId);
        plugin.Settle(before.Single().GatewayReference);

        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.NeedsAttention);
        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.NeedsAttention);

        var (invoice, pending) = await ReadAsync(host, invoiceId);
        invoice.Transactions.Where(t => t.Type == InvoiceTransactionType.Refund).Should().ContainSingle()
            .Which.TransactionId.Should().NotBe(before.Single().GatewayReference);
        pending.Single().Should().Match<PendingGatewayRefund>(p =>
            p.Status == PendingGatewayRefundStatus.NeedsAttention
            && p.AttentionReason != null
            && p.CheckedAt != null
            && p.ResolvedAt == null);
        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            (await context.ReservedByPendingRefundsAsync(invoiceId, module: null, CancellationToken.None)).Should().Be(10m);
        }

        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var read = await admin.GetFromJsonAsync<JsonElement>($"/api/billing/{invoiceId}");
        var row = read.GetProperty("pendingRefunds").EnumerateArray().Should().ContainSingle().Subject;
        row.GetProperty("status").GetString().Should().Be(nameof(PendingGatewayRefundStatus.NeedsAttention));
        row.GetProperty("attentionReason").GetString().Should().NotBeNullOrWhiteSpace();
    }

    /// <summary>
    /// A paid-out refund that meets another refund of the invoice still in flight stays pending with its check stamped, and
    /// is recorded once that refund is no longer in flight.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompletedRefund_WhileAnotherRefundIsInFlight_StaysPendingAndIsChecked()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        var (_, before) = await ReadAsync(host, invoiceId);
        await ClaimRefundAsync(host, invoiceId);
        plugin.Settle(before.Single().GatewayReference);

        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.Pending);

        var (waiting, pending) = await ReadAsync(host, invoiceId);
        waiting.AmountRefunded.Should().Be(0m);
        pending.Single().CheckedAt.Should().NotBeNull();
        pending.Single().AttentionReason.Should().BeNull();
    }

    /// <summary>A paid-out refund is recorded on the ledger under the gateway order it was paid back on.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CompletedRefund_KeepsItsGatewayOrderOnTheLedger()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        var (_, before) = await ReadAsync(host, invoiceId);
        plugin.Settle(before.Single().GatewayReference);

        (await SettleAsync(host, before.Single().Id)).Should().Be(PendingGatewayRefundStatus.Completed);

        using var scope = host.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().Transactions.AsNoTracking()
            .SingleAsync(t => t.InvoiceId == invoiceId && t.Source == TransactionSource.GatewayRefund);
        row.GatewayOrderId.Should().Be(before.Single().GatewayOrderId);
    }

    /// <summary>The admin invoice read lists the pending refund and holds its amount out of what can still be refunded.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task InvoiceRead_ListsThePendingRefundAndReservesItsAmount()
    {
        var (host, _) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 30m);

        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        var invoice = await admin.GetFromJsonAsync<JsonElement>($"/api/billing/{invoiceId}");

        invoice.GetProperty("refundableAmount").GetDecimal().Should().Be(70m);
        invoice.GetProperty("creditableAmount").GetDecimal().Should().Be(70m);
        var pending = invoice.GetProperty("pendingRefunds").EnumerateArray().Should().ContainSingle().Subject;
        pending.GetProperty("amount").GetDecimal().Should().Be(30m);
        pending.GetProperty("currency").GetString().Should().Be("USD");
        pending.GetProperty("status").GetString().Should().Be(nameof(PendingGatewayRefundStatus.Pending));
        pending.GetProperty("claimUrl").GetString().Should().StartWith("https://");
    }

    /// <summary>Checking now asks the plugin, records a paid-out refund once and returns the refund as it stands.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Check_SettlesTheRefundAndReturnsIt()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        var (_, before) = await ReadAsync(host, invoiceId);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);

        var stillWaiting = await admin.PostAsync($"/api/billing/{invoiceId}/pending-refunds/{before.Single().Id}/check", content: null);
        plugin.Settle(before.Single().GatewayReference);
        var paidOut = await admin.PostAsync($"/api/billing/{invoiceId}/pending-refunds/{before.Single().Id}/check", content: null);

        stillWaiting.StatusCode.Should().Be(HttpStatusCode.OK);
        var waiting = await stillWaiting.Content.ReadFromJsonAsync<JsonElement>();
        waiting.GetProperty("status").GetString().Should().Be(nameof(PendingGatewayRefundStatus.Pending));
        waiting.GetProperty("checkedAt").ValueKind.Should().NotBe(JsonValueKind.Null);
        waiting.GetProperty("resolvedAt").ValueKind.Should().Be(JsonValueKind.Null);
        paidOut.StatusCode.Should().Be(HttpStatusCode.OK);
        var done = await paidOut.Content.ReadFromJsonAsync<JsonElement>();
        done.GetProperty("status").GetString().Should().Be(nameof(PendingGatewayRefundStatus.Completed));
        done.GetProperty("resolvedAt").ValueKind.Should().NotBe(JsonValueKind.Null);
        var (invoice, _) = await ReadAsync(host, invoiceId);
        invoice.AmountRefunded.Should().Be(10m);
    }

    /// <summary>A refund of another invoice, or none at all, is answered as not found and is not touched.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Check_OfAnotherInvoicesRefund_ReturnsNotFound()
    {
        var (host, plugin) = BuildHost();
        var invoiceId = await PaidThroughGatewayAsync(host);
        var otherInvoiceId = await PaidThroughGatewayAsync(host);
        await RefundAsync(host, invoiceId, 10m);
        var (_, before) = await ReadAsync(host, invoiceId);
        plugin.Settle(before.Single().GatewayReference);
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);

        var wrongInvoice = await admin.PostAsync($"/api/billing/{otherInvoiceId}/pending-refunds/{before.Single().Id}/check", content: null);
        var missing = await admin.PostAsync($"/api/billing/{invoiceId}/pending-refunds/{BillingTestSeeds.NoSuchId}/check", content: null);

        wrongInvoice.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await BillingTestSeeds.CodeOfAsync(wrongInvoice)).Should().Be(HostpanelErrorCodes.PENDING_GATEWAY_REFUND_NOT_FOUND);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var (_, after) = await ReadAsync(host, invoiceId);
        after.Single().Status.Should().Be(PendingGatewayRefundStatus.Pending);
    }

    /// <summary>Staff only: anonymous callers get 401, a client account gets 403, and a non-positive id is refused with 400.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Check_IsForStaffOnly()
    {
        var anonymous = await factory.CreateClient().PostAsync("/api/billing/1/pending-refunds/1/check", content: null);
        var (client, _, _, _) = await BillingTestSeeds.RegisterClientAsync(factory, null, "pending-refund-client");

        var asClient = await client.PostAsync("/api/billing/1/pending-refunds/1/check", content: null);
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        var nonPositive = await admin.PostAsync("/api/billing/1/pending-refunds/0/check", content: null);

        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        asClient.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        nonPositive.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Builds a host whose bank gateway is a fake whose refunds start pending.</summary>
    /// <returns>The host and the plugin it resolves to.</returns>
    private (WebApplicationFactory<Program> Host, PendingRefundPlugin Plugin) BuildHost()
    {
        var plugin = new PendingRefundPlugin();
        var resolver = new FakePaymentPluginResolver();
        resolver.Register(HostedGateway, plugin);
        var host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IPaymentPluginResolver>(resolver)));
        return (host, plugin);
    }

    /// <summary>Asks for a gateway refund, as an administrator would.</summary>
    /// <param name="host">The host to ask.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="amount">The amount.</param>
    /// <returns>The response.</returns>
    private async Task<HttpResponseMessage> RefundAsync(WebApplicationFactory<Program> host, int invoiceId, decimal amount)
    {
        var admin = await AuthTestSeeds.AdminClientAsync(factory, host);
        return await admin.PostAsJsonAsync($"/api/billing/{invoiceId}/refund", new
        {
            amount,
            refundType = nameof(RefundType.Gateway),
        });
    }

    /// <summary>Runs the settler for one pending refund in its own scope.</summary>
    /// <param name="host">The host.</param>
    /// <param name="pendingRefundId">The pending refund.</param>
    /// <returns>Where it stands afterwards.</returns>
    private static async Task<PendingGatewayRefundStatus?> SettleAsync(WebApplicationFactory<Program> host, int pendingRefundId)
    {
        using var scope = host.Services.CreateScope();
        var settler = scope.ServiceProvider.GetRequiredService<PendingGatewayRefundSettler>();
        return await settler.SettleAsync(pendingRefundId, CancellationToken.None);
    }

    /// <summary>Refunds what the invoice still holds as a manual refund, so the invoice is Refunded and takes no other refund.</summary>
    /// <param name="host">The host.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>A task that completes once saved.</returns>
    private static async Task RefundInFullManuallyAsync(WebApplicationFactory<Program> host, int invoiceId)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var invoice = await context.Invoices.Include(i => i.Items).Include(i => i.Transactions)
            .FirstAsync(i => i.Id == invoiceId, CancellationToken.None);
        context.Transactions.Add(invoice.AddRefund(
            TestMoments.Seeded, "Manual", $"manual-{Guid.NewGuid():N}", invoice.RefundableAmount, 0m, null,
            addedToCredit: false, TransactionSource.Manual));
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Claims the invoice for another refund now, as a refund waiting for its gateway does.</summary>
    /// <param name="host">The host.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>A task that completes once saved.</returns>
    private static async Task ClaimRefundAsync(WebApplicationFactory<Program> host, int invoiceId)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
        var invoice = await context.Invoices.Include(i => i.Items).Include(i => i.Transactions)
            .FirstAsync(i => i.Id == invoiceId, CancellationToken.None);
        invoice.BeginRefund(now);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Reads an invoice with its transactions and its pending refunds.</summary>
    /// <param name="host">The host.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>The invoice and its pending refunds, oldest first.</returns>
    private static async Task<(Invoice Invoice, List<PendingGatewayRefund> Pending)> ReadAsync(
        WebApplicationFactory<Program> host, int invoiceId)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var invoice = await context.Invoices.AsNoTracking().Include(i => i.Transactions)
            .FirstAsync(i => i.Id == invoiceId, CancellationToken.None);
        var pending = await context.PendingGatewayRefunds.AsNoTracking()
            .Where(p => p.InvoiceId == invoiceId).OrderBy(p => p.Id).ToListAsync(CancellationToken.None);
        return (invoice, pending);
    }

    /// <summary>Seeds a 100 USD invoice settled in full through the hosted gateway.</summary>
    /// <param name="host">The host whose database is seeded.</param>
    /// <returns>The invoice id.</returns>
    private static async Task<int> PaidThroughGatewayAsync(WebApplicationFactory<Program> host)
    {
        var clientId = await BillingTestSeeds.SeedClientAsync(host);
        var now = TestMoments.Seeded;

        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var invoice = Invoice.Create(clientId, now.AddDays(7), "USD", now);
        invoice.AddItem("Hosting", 100m, 1);
        context.Invoices.Add(invoice);
        await context.SaveChangesAsync(CancellationToken.None);

        invoice.SetGatewaySession(HostedGateway, $"order-{Guid.NewGuid():N}", now);
        context.Transactions.Add(invoice.Settle(HostedGateway, $"tx-{Guid.NewGuid():N}", now, TransactionSource.GatewayPayment)!);
        await context.SaveChangesAsync(CancellationToken.None);
        return invoice.Id;
    }

    /// <summary>
    /// A payment plugin whose refunds start pending with a claim link and end when the test settles or expires them. A
    /// repeated refund id answers the first reference.
    /// </summary>
    private sealed class PendingRefundPlugin : IPaymentRefundStatePlugin
    {
        /// <summary>The reference first answered for each refund id.</summary>
        private readonly Dictionary<string, string> _refunds = [];

        /// <summary>The references paid out.</summary>
        private readonly HashSet<string> _settled = [];

        /// <summary>The references that ended without a payout.</summary>
        private readonly HashSet<string> _expired = [];

        /// <summary>Gets how many refunds were really started.</summary>
        public int StartedRefunds => _refunds.Count;

        /// <summary>Gets the reference of the last refund started.</summary>
        public string? LastReference { get; private set; }

        /// <summary>Gets or sets whether a state read fails as if the gateway could not be reached.</summary>
        public bool Unreachable { get; set; }

        /// <inheritdoc />
        public string CurrencyCode => "840";

        /// <summary>Marks a refund paid out.</summary>
        /// <param name="reference">The reference.</param>
        public void Settle(string reference) => _settled.Add(reference);

        /// <summary>Marks a refund ended without a payout.</summary>
        /// <param name="reference">The reference.</param>
        public void Expire(string reference) => _expired.Add(reference);

        /// <inheritdoc />
        public Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <inheritdoc />
        public Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <inheritdoc />
        public Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct) =>
            throw new InvalidOperationException("The host must start the refund through StartRefundAsync.");

        /// <inheritdoc />
        public Task<PaymentRefundResult> StartRefundAsync(RefundInstruction instruction, CancellationToken ct)
        {
            if (!_refunds.TryGetValue(instruction.RefundId, out var reference))
            {
                reference = $"payout-{Guid.NewGuid():N}";
                _refunds[instruction.RefundId] = reference;
            }

            LastReference = reference;
            return Task.FromResult(PaymentRefundResult.Pending(reference, new Uri($"https://pay.example.com/claim/{reference}")));
        }

        /// <inheritdoc />
        public Task<PaymentRefundResult> GetRefundStateAsync(
            RefundInstruction instruction, string gatewayReference, CancellationToken ct)
        {
            if (Unreachable)
            {
                throw new HttpRequestException("The gateway could not be reached.");
            }

            var result = _settled.Contains(gatewayReference) ? PaymentRefundResult.Completed(gatewayReference)
                : _expired.Contains(gatewayReference) ? PaymentRefundResult.Failed(gatewayReference)
                : PaymentRefundResult.Pending(gatewayReference);
            return Task.FromResult(result);
        }
    }
}
