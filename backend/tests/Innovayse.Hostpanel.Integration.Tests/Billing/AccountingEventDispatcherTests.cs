using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// <see cref="AccountingEventDispatcher"/> against Postgres: the events of one document reach a plugin in the order they
/// happened, a plugin that throws gets the event again after its back-off while later events of the document wait, a refund
/// event carries that refund's own amount and date, and the document carries the client's billing identity only.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class AccountingEventDispatcherTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Issue, payment, paid and refund are delivered in that order, each with its own key.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task EventsOfOneDocument_ArriveInOrder()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var invoiceId = await PaidAndRefundedAsync(scenario);

        await scenario.RunPassAsync();

        var events = scenario.First.Plugin.Events.Where(e => e.Document.DocumentId == invoiceId).ToList();
        events.Select(e => e.Kind).Should().Equal(
            BillingDocumentEventKind.InvoiceIssued,
            BillingDocumentEventKind.PaymentRecorded,
            BillingDocumentEventKind.InvoicePaid,
            BillingDocumentEventKind.Refunded);
        events.Select(e => e.IdempotencyKey).Should().OnlyHaveUniqueItems();
        (await scenario.InvoiceRecordsAsync(invoiceId)).Should().OnlyContain(r => r.Status == AccountingEventStatus.Done);
    }

    /// <summary>
    /// A refund event carries that refund's own amount and date, not the running total, and the document lists each refund
    /// and payment as its own entry.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task RefundEvent_CarriesItsOwnAmountAndDate()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        var paidAt = TestMoments.Seeded;
        var firstAt = paidAt.AddDays(1);
        var secondAt = paidAt.AddDays(2);
        await scenario.MutateAsync(invoiceId, i => i.Settle("manual", "pay-own", paidAt, TransactionSource.Manual));
        await scenario.MutateAsync(invoiceId, i => i.AddRefund(firstAt, "manual", "ref-a", 3m, 0m, null, false, TransactionSource.Manual));
        await scenario.MutateAsync(invoiceId, i => i.AddRefund(secondAt, "manual", "ref-b", 5m, 0m, null, false, TransactionSource.Manual));

        await scenario.RunPassAsync();

        var refunds = scenario.First.Plugin.Events.Where(e => e.Kind == BillingDocumentEventKind.Refunded).ToList();
        refunds.Should().HaveCount(2);
        refunds.Select(e => (e.Refund!.Amount, e.Refund.RefundedAt)).Should().Equal((3m, firstAt), (5m, secondAt));
        refunds.Should().OnlyContain(e => e.Payment == null);
        refunds[^1].Document.AmountRefunded.Should().Be(8m);
        refunds[^1].Document.Refunds.Select(r => r.Amount).Should().Equal(3m, 5m);
        refunds[^1].Document.Status.Should().Be(BillingDocumentStatus.PartiallyRefunded);
        scenario.First.Plugin.Events.Single(e => e.Kind == BillingDocumentEventKind.PaymentRecorded).Payment!.Amount.Should().Be(20m);
    }

    /// <summary>
    /// A plugin that throws fails only that attempt: the record backs off, the later events of the same document wait behind
    /// it, and once the back-off is over the same event comes again with the same key and the rest follow.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ThrowingPlugin_IsRetriedAndHoldsBackLaterEvents()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        await scenario.MutateAsync(invoiceId, i => i.Settle("manual", "pay-retry", TestMoments.Seeded, TransactionSource.Manual));
        var failOnce = true;
        scenario.First.Plugin.Behaviour = (_, _) =>
        {
            if (failOnce)
            {
                failOnce = false;
                throw new InvalidOperationException("ledger offline");
            }

            return Task.CompletedTask;
        };

        await scenario.RunPassAsync();

        var afterFirst = await scenario.InvoiceRecordsAsync(invoiceId);
        afterFirst[0].Status.Should().Be(AccountingEventStatus.Pending);
        afterFirst[0].LastErrorCode.Should().Be(BillingErrors.AccountingPluginFailed);
        afterFirst.Skip(1).Should().OnlyContain(r => r.Status == AccountingEventStatus.Pending && r.Attempts == 0);
        scenario.First.Plugin.Events.Should().ContainSingle();

        scenario.Clock.Advance(AccountingEventRecord.InitialBackoff);
        await scenario.RunPassAsync();

        var events = scenario.First.Plugin.Events.Where(e => e.Document.DocumentId == invoiceId).ToList();
        events.Select(e => e.Kind).Should().Equal(
            BillingDocumentEventKind.InvoiceIssued,
            BillingDocumentEventKind.InvoiceIssued,
            BillingDocumentEventKind.PaymentRecorded,
            BillingDocumentEventKind.InvoicePaid);
        events[0].IdempotencyKey.Should().Be(events[1].IdempotencyKey);
        (await scenario.InvoiceRecordsAsync(invoiceId)).Should().OnlyContain(r => r.Status == AccountingEventStatus.Done);
    }

    /// <summary>
    /// The document carries the client's billing identity, the plugin's own client reference and a version; nothing else
    /// of the client.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Document_CarriesTheBillingIdentityOnly()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);

        await scenario.RunPassAsync();

        var document = scenario.First.Plugin.Events.Single(e => e.Document.DocumentId == invoiceId).Document;
        document.Kind.Should().Be(BillingDocumentKind.Invoice);
        document.Number.Should().Be(invoiceId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        document.Status.Should().Be(BillingDocumentStatus.Open);
        document.Total.Should().Be(20m);
        document.Lines.Should().ContainSingle().Which.ProductId.Should().Be(42);
        document.Version.Should().BePositive();
        document.Client.ClientId.Should().Be(clientId);
        document.Client.DisplayName.Should().Be("Analytical Ltd");
        document.Client.CompanyName.Should().Be("Analytical Ltd");
        document.Client.ClientRef.Should().NotBeNullOrWhiteSpace();
        document.Client.ToString().Should().NotContain("Analytical", "every personal member is kept out of the printed record");
    }

    /// <summary>Seeds an issued invoice that was paid and then refunded in part.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <returns>The invoice id.</returns>
    private static async Task<int> PaidAndRefundedAsync(AccountingSyncScenario scenario)
    {
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        var now = TestMoments.Seeded;
        await scenario.MutateAsync(invoiceId, i => i.Settle("manual", "pay-order", now, TransactionSource.Manual));
        await scenario.MutateAsync(invoiceId, i => i.AddRefund(now, "manual", "ref-order", 4m, 0m, null, false, TransactionSource.Manual));
        return invoiceId;
    }
}
