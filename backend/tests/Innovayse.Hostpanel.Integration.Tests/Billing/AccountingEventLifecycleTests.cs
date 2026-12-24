using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Application.Billing.Commands.RetryAccountingEvent;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// The accounting event outbox beyond the plain path, against Postgres: deleting a cancelled invoice keeps its undelivered
/// records and they are still delivered from the kept snapshot; applying a credit note raises its own event; a record that
/// failed for good blocks its document until an administrator retries it, and only a failed record may be retried.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class AccountingEventLifecycleTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>
    /// A cancelled invoice deleted before its events went out keeps its records; the dispatcher then delivers the issued and
    /// voided events from the snapshot, with the keys they always had.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task DeletedCancelledInvoice_StillDeliversItsVoidedEvent()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        await scenario.MutateAsync(invoiceId, i => i.Cancel(scenario.Clock.GetUtcNow()));

        await DeleteInvoiceAsync(scenario, invoiceId);

        var kept = await DeletedInvoiceRecordsAsync(scenario, invoiceId);
        kept.Select(r => r.Kind).Should().Equal(AccountingEventKind.InvoiceIssued, AccountingEventKind.InvoiceVoided);
        kept.Should().OnlyContain(r => r.InvoiceId == null && r.DocumentSnapshot != null);

        await scenario.RunPassAsync();

        var events = scenario.First.Plugin.Events.Where(e => e.Document.DocumentId == invoiceId).ToList();
        events.Select(e => e.Kind).Should().Equal(BillingDocumentEventKind.InvoiceIssued, BillingDocumentEventKind.InvoiceVoided);
        events[^1].IdempotencyKey.Should().StartWith($"billing:invoice:{invoiceId}:voided:");
        events[^1].Document.Status.Should().Be(BillingDocumentStatus.Voided);
        (await DeletedInvoiceRecordsAsync(scenario, invoiceId))
            .Should().OnlyContain(r => r.Status == AccountingEventStatus.Done && r.DocumentSnapshot == null);
    }

    /// <summary>Delivered records of a deleted invoice are kept by their ids, without a snapshot.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task DeletedInvoice_KeepsDeliveredRecordsWithoutSnapshot()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        await scenario.MutateAsync(invoiceId, i => i.Cancel(scenario.Clock.GetUtcNow()));
        await scenario.RunPassAsync();

        await DeleteInvoiceAsync(scenario, invoiceId);

        (await DeletedInvoiceRecordsAsync(scenario, invoiceId))
            .Should().HaveCount(2).And.OnlyContain(r => r.Status == AccountingEventStatus.Done && r.DocumentSnapshot == null);
    }

    /// <summary>A credit note going from issued to applied records an applied event after its issued one.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AppliedCreditNote_WritesAppliedEvent()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        await scenario.MutateAsync(invoiceId, i => i.Settle("manual", "pay-applied", TestMoments.Seeded, TransactionSource.Manual));
        var noteId = await scenario.IssueCreditNoteAsync(invoiceId);

        using (var scope = scenario.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var note = await db.CreditNotes.Include(n => n.Items).SingleAsync(n => n.Id == noteId);
            note.MarkApplied(scenario.Clock.GetUtcNow(), null);
            await db.SaveChangesAsync(CancellationToken.None);
        }

        var records = await scenario.CreditNoteRecordsAsync(noteId);
        records.Select(r => r.Kind).Should().Equal(AccountingEventKind.CreditNoteIssued, AccountingEventKind.CreditNoteApplied);
        records[^1].IdempotencyKey.Should().Be($"billing:creditnote:{noteId}:applied");

        await scenario.RunPassAsync();
        scenario.First.Plugin.Events.Where(e => e.Document.DocumentId == noteId && e.Document.Kind == BillingDocumentKind.CreditNote)
            .Select(e => e.Kind)
            .Should().Equal(BillingDocumentEventKind.CreditNoteIssued, BillingDocumentEventKind.CreditNoteApplied);
    }

    /// <summary>A record that failed for good holds its document back until it is retried; then both go out in order.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task FailedRecord_BlocksUntilRetried()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        scenario.First.Plugin.Behaviour = (_, _) => throw new InvalidOperationException("ledger down");

        for (var attempt = 0; attempt < AccountingEventRecord.MaxAttempts; attempt++)
        {
            await scenario.RunPassAsync();
            scenario.Clock.Advance(AccountingEventRecord.MaxBackoff);
        }

        var issued = (await scenario.InvoiceRecordsAsync(invoiceId)).Single();
        issued.Status.Should().Be(AccountingEventStatus.Failed);
        await scenario.MutateAsync(invoiceId, i => i.Cancel(scenario.Clock.GetUtcNow()));
        scenario.First.Plugin.Behaviour = null;
        await scenario.RunPassAsync();
        (await scenario.InvoiceRecordsAsync(invoiceId))[^1].Status.Should().Be(AccountingEventStatus.Pending, "it waits behind the failed one");

        (await RetryAsync(scenario, issued.Id)).IsSuccess.Should().BeTrue();

        (await DeliveredAfterRetryAsync(scenario, invoiceId)).Should().OnlyContain(r => r.Status == AccountingEventStatus.Done);
    }

    /// <summary>
    /// Runs passes until every record of the invoice is delivered or the bounded wait runs out. The retry also publishes a
    /// dispatch of its own, which may claim a record while the test's pass runs, so one pass alone can see it still processing.
    /// </summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>The records of the invoice after the last pass.</returns>
    private static async Task<List<AccountingEventRecord>> DeliveredAfterRetryAsync(AccountingSyncScenario scenario, int invoiceId)
    {
        var records = new List<AccountingEventRecord>();
        for (var attempt = 0; attempt < 50; attempt++)
        {
            await scenario.RunPassAsync();
            records = await scenario.InvoiceRecordsAsync(invoiceId);
            if (records.All(r => r.Status == AccountingEventStatus.Done))
            {
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        return records;
    }

    /// <summary>A record that has not failed is not retried, and an unknown id is not found.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Retry_RefusesUnknownAndUnfailedRecords()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        var pending = (await scenario.InvoiceRecordsAsync(invoiceId)).Single();

        (await RetryAsync(scenario, pending.Id)).ErrorCode.Should().Be(HostpanelErrorCodes.ACCOUNTING_EVENT_NOT_RETRYABLE);
        (await RetryAsync(scenario, int.MaxValue)).ErrorCode.Should().Be(HostpanelErrorCodes.ACCOUNTING_EVENT_NOT_FOUND);
    }

    /// <summary>Deletes an invoice through the change tracker, as the delete use cases do.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>A task that completes when the delete is saved.</returns>
    private static async Task DeleteInvoiceAsync(AccountingSyncScenario scenario, int invoiceId)
    {
        using var scope = scenario.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Invoices.Remove(await db.Invoices.SingleAsync(i => i.Id == invoiceId));
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Reads the kept records of a deleted invoice, in recorded order.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="invoiceId">The deleted invoice.</param>
    /// <returns>The records, untracked.</returns>
    private static async Task<List<AccountingEventRecord>> DeletedInvoiceRecordsAsync(AccountingSyncScenario scenario, int invoiceId)
    {
        using var scope = scenario.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AccountingEventRecords
            .AsNoTracking()
            .Where(r => r.DeletedInvoiceId == invoiceId && r.PluginId == scenario.First.PluginId)
            .OrderBy(r => r.Id)
            .ToListAsync(CancellationToken.None);
    }

    /// <summary>Sends the retry command through the bus, as the admin endpoint does.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="recordId">The record.</param>
    /// <returns>The outcome.</returns>
    private static async Task<Result> RetryAsync(AccountingSyncScenario scenario, int recordId)
    {
        using var scope = scenario.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync<Result>(new RetryAccountingEventCommand(recordId), CancellationToken.None);
    }
}
