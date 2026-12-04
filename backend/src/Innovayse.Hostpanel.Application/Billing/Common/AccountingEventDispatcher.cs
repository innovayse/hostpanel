using Hostpanel.Sdk.Plugins.Accounting;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// One pass of the accounting sync dispatch: takes the <see cref="AccountingEventRecord"/>s that are due, one at a time,
/// builds the event from the document as it stands now and hands it to the plugin the record names, then records whether
/// it accepted. The scheduled chain and the pass kicked after a billing change both run it.
/// </summary>
/// <remarks>
/// <para>
/// Delivery is at least once, exactly as in <see cref="FulfilmentDispatcher"/>: a record is claimed and saved before the
/// plugin is called, a lost claim runs out and counts as a failed attempt, and a plugin keys its work on the event's
/// idempotency key.
/// </para>
/// <para>
/// For one plugin the events of one document go in the order they were recorded: a record waits while an earlier record of
/// the same plugin and document is not done, a failed one included until an administrator retries it, so a ledger never
/// sees a refund before the payment it returns. Records of different documents do not wait for each other. A record whose plugin is not enabled is left alone,
/// with no attempt spent, until the plugin is.
/// </para>
/// <para>
/// The event carries the document as it is when delivered, with its <see cref="BillingDocument.Version"/>, not as it was
/// when the change happened; the payment or refund an entry event names is that transaction's own amount and date. A
/// plugin that throws or does not answer in time fails only its own attempt, recorded as a code; its text is only logged.
/// </para>
/// </remarks>
public sealed class AccountingEventDispatcher
{
    /// <summary>The data context the records are read and saved through.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the accounting sync plugins an admin has switched on.</summary>
    private readonly IAccountingSyncPluginResolver _plugins;

    /// <summary>Reads the documents as each plugin receives them.</summary>
    private readonly BillingDocumentReader _documents;

    /// <summary>The timings of the dispatch: batch size, call timeout and claim lease.</summary>
    private readonly IOptions<ScheduledJobsOptions> _options;

    /// <summary>The clock every moment in a pass is read from.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger; it names records, documents and plugins by id only.</summary>
    private readonly ILogger<AccountingEventDispatcher> _logger;

    /// <summary>Initializes a new instance of the <see cref="AccountingEventDispatcher"/> class.</summary>
    /// <param name="context">The data context the records are read and saved through.</param>
    /// <param name="plugins">Resolves the accounting sync plugins an admin has switched on.</param>
    /// <param name="documents">Reads the documents as each plugin receives them.</param>
    /// <param name="options">The timings of the dispatch.</param>
    /// <param name="clock">The clock every moment in a pass is read from.</param>
    /// <param name="logger">Structured logger.</param>
    public AccountingEventDispatcher(
        IHostpanelDbContext context,
        IAccountingSyncPluginResolver plugins,
        BillingDocumentReader documents,
        IOptions<ScheduledJobsOptions> options,
        IClock clock,
        ILogger<AccountingEventDispatcher> logger)
    {
        _context = context;
        _plugins = plugins;
        _documents = documents;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>
    /// Runs one pass: delivers due records, at most one batch, until none is left that may go. A failing delivery is
    /// recorded on its record and never stops the pass; only a cancellation of <paramref name="ct"/> ends it early.
    /// </summary>
    /// <param name="ct">The handler cancellation token.</param>
    /// <returns>A task that completes when the pass ended.</returns>
    public async Task RunAsync(CancellationToken ct)
    {
        // Asked before the plugins are resolved: most passes find nothing, and resolving reads settings.
        if (!await _context.AccountingEventRecords.AnyAsync(AccountingEventRecord.DueFilter(_clock.UtcNow), ct))
        {
            return;
        }

        var plugins = (await _plugins.ResolveAllAsync(ct)).ToDictionary(p => p.PluginId, p => p.Plugin, StringComparer.Ordinal);
        if (plugins.Count == 0)
        {
            _logger.LogInformation("Accounting events are due but no accounting sync plugin is enabled.");
            return;
        }

        var pluginIds = plugins.Keys.ToList();
        var delivered = 0;
        var notDelivered = 0;
        for (var attempted = 0; attempted < _options.Value.AccountingSyncBatchSize; attempted++)
        {
            var now = _clock.UtcNow;
            var record = await NextReadyAsync(pluginIds, now, ct);
            if (record is null)
            {
                break;
            }

            if (await DeliverAsync(record, plugins[record.PluginId], now, ct))
            {
                delivered++;
            }
            else
            {
                notDelivered++;
            }
        }

        _logger.LogInformation("Accounting dispatch: {Delivered} delivered, {NotDelivered} not delivered.", delivered, notDelivered);
    }

    /// <summary>
    /// Builds the event a record stands for, from the document as it is now: the payment or refund an entry event names is
    /// that transaction's own entry, never a total.
    /// </summary>
    /// <param name="record">The record, saved.</param>
    /// <param name="documents">Reads the documents as the record's plugin receives them.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The event, or <see langword="null"/> when the document or the transaction it names can no longer be read. The document
    /// of a record whose document was deleted is the snapshot kept at the delete.
    /// </returns>
    internal static async Task<BillingDocumentEvent?> BuildEventAsync(
        AccountingEventRecord record, BillingDocumentReader documents, CancellationToken ct)
    {
        // A record whose document was deleted is delivered from the snapshot kept when it was.
        BillingDocument? document;
        if (record.DocumentSnapshot is { } snapshot)
        {
            document = BillingDocumentSnapshot.Deserialize(snapshot);
        }
        else if (record.IsDocumentDeleted)
        {
            document = null;
        }
        else
        {
            document = record.CreditNoteId is { } noteId
                ? await documents.FindCreditNoteAsync(record.PluginId, noteId, ct)
                : await documents.FindInvoiceAsync(record.PluginId, record.InvoiceId!.Value, ct);
        }

        if (document is null)
        {
            return null;
        }

        BillingPayment? payment = null;
        BillingRefund? refund = null;
        if (record.Kind == AccountingEventKind.Refunded)
        {
            refund = document.Refunds.SingleOrDefault(r => r.RefundId == record.SubjectTransactionId);
            if (refund is null)
            {
                return null;
            }
        }
        else if (record.SubjectTransactionId is { } entryId)
        {
            payment = document.Payments.SingleOrDefault(p => p.PaymentId == entryId);
            if (payment is null)
            {
                return null;
            }
        }

        return new BillingDocumentEvent(record.IdempotencyKey, KindOf(record.Kind), record.CreatedAt, document, payment, refund);
    }

    /// <summary>Maps the host's event kind to the SDK's; an explicit arm per kind, so a new kind is mapped on purpose.</summary>
    /// <param name="kind">The host's kind.</param>
    /// <returns>The SDK's kind.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    internal static BillingDocumentEventKind KindOf(AccountingEventKind kind)
    {
        return kind switch
        {
            AccountingEventKind.InvoiceIssued => BillingDocumentEventKind.InvoiceIssued,
            AccountingEventKind.InvoiceUpdated => BillingDocumentEventKind.InvoiceUpdated,
            AccountingEventKind.InvoicePaid => BillingDocumentEventKind.InvoicePaid,
            AccountingEventKind.InvoiceVoided => BillingDocumentEventKind.InvoiceVoided,
            AccountingEventKind.PaymentRecorded => BillingDocumentEventKind.PaymentRecorded,
            AccountingEventKind.PaymentReversed => BillingDocumentEventKind.PaymentReversed,
            AccountingEventKind.Refunded => BillingDocumentEventKind.Refunded,
            AccountingEventKind.CreditNoteIssued => BillingDocumentEventKind.CreditNoteIssued,
            AccountingEventKind.CreditNoteVoided => BillingDocumentEventKind.CreditNoteVoided,
            AccountingEventKind.CreditNoteApplied => BillingDocumentEventKind.CreditNoteApplied,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The accounting event kind has no SDK counterpart."),
        };
    }

    /// <summary>Spaces the delivery ranks of one save's records apart in the ordering key, wider than any record id.</summary>
    private const long RankStride = 1L << 40;

    /// <summary>
    /// Reads the record to deliver next: the one longest due among those whose plugin is enabled and that no earlier
    /// unfinished record of the same plugin and document holds back. Read again before every delivery, so a record
    /// unblocked by the one just delivered is found in the same pass.
    /// </summary>
    /// <param name="pluginIds">The ids of the enabled plugins.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The tracked record, or <see langword="null"/> when none is ready.</returns>
    private Task<AccountingEventRecord?> NextReadyAsync(List<string> pluginIds, DateTimeOffset now, CancellationToken ct)
    {
        var unfinished = _context.AccountingEventRecords.Where(e => e.Status != AccountingEventStatus.Done);

        // The id is the order the changes were recorded in, except among the records one save wrote for one document (the
        // same non-zero document version): the database inserts a record bound to a transaction of that save after the
        // records that are not, so those go by their delivery rank (issue, update, payment or reversal, paid, refund, void)
        // and then by id. The ranks are the ones of AccountingEventRecord.DeliveryRank. Null equals null here, as EF compares
        // nullable columns. A document is matched existing or deleted, so the records of a deleted document keep their order.
        return _context.AccountingEventRecords
            .Where(AccountingEventRecord.DueFilter(now))
            .Where(r => pluginIds.Contains(r.PluginId))
            .Where(r => !unfinished.Any(e => e.PluginId == r.PluginId
                && ((((e.DocumentVersion == r.DocumentVersion && r.DocumentVersion != 0)
                        ? (e.Kind == AccountingEventKind.InvoiceIssued || e.Kind == AccountingEventKind.CreditNoteIssued ? 0
                            : e.Kind == AccountingEventKind.InvoiceUpdated ? 1
                            : e.Kind == AccountingEventKind.PaymentRecorded || e.Kind == AccountingEventKind.PaymentReversed ? 2
                            : e.Kind == AccountingEventKind.InvoicePaid || e.Kind == AccountingEventKind.CreditNoteApplied ? 3
                            : e.Kind == AccountingEventKind.Refunded ? 4
                            : 5)
                        : 0) * RankStride) + e.Id)
                    < ((((e.DocumentVersion == r.DocumentVersion && r.DocumentVersion != 0)
                        ? (r.Kind == AccountingEventKind.InvoiceIssued || r.Kind == AccountingEventKind.CreditNoteIssued ? 0
                            : r.Kind == AccountingEventKind.InvoiceUpdated ? 1
                            : r.Kind == AccountingEventKind.PaymentRecorded || r.Kind == AccountingEventKind.PaymentReversed ? 2
                            : r.Kind == AccountingEventKind.InvoicePaid || r.Kind == AccountingEventKind.CreditNoteApplied ? 3
                            : r.Kind == AccountingEventKind.Refunded ? 4
                            : 5)
                        : 0) * RankStride) + r.Id)
                && (e.InvoiceId ?? e.DeletedInvoiceId) == (r.InvoiceId ?? r.DeletedInvoiceId)
                && (e.CreditNoteId ?? e.DeletedCreditNoteId) == (r.CreditNoteId ?? r.DeletedCreditNoteId)))
            .OrderBy(r => r.NextAttemptAt)
            .ThenBy(r => r.Id)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>Claims one record, builds its event, calls its plugin and records the outcome. Nothing a plugin does is thrown from here.</summary>
    /// <param name="record">The record to deliver, as read.</param>
    /// <param name="plugin">The plugin the record names.</param>
    /// <param name="now">The moment the record was found due (UTC).</param>
    /// <param name="ct">The handler cancellation token.</param>
    /// <returns><see langword="true"/> when the plugin accepted the delivery.</returns>
    private async Task<bool> DeliverAsync(AccountingEventRecord record, IAccountingSyncPlugin plugin, DateTimeOffset now, CancellationToken ct)
    {
        if (!await ClaimAsync(record, now, ct))
        {
            return false;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.Value.AccountingSyncCallTimeout);
        try
        {
            var billingEvent = await BuildEventAsync(record, _documents, ct);
            if (billingEvent is null)
            {
                Fail(record, BillingErrors.AccountingDocumentUnavailable, null);
            }
            else
            {
                await plugin.OnBillingDocumentEventAsync(billingEvent, timeout.Token);
                record.MarkDone(_clock.UtcNow);
            }
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested && JobFailure.IsFailure(ex, ct))
        {
            // The linked token is cancelled while the handler token is not: the call outlived its own timeout.
            Fail(record, BillingErrors.AccountingPluginTimedOut, ex);
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            Fail(record, BillingErrors.AccountingPluginFailed, ex);
        }

        return await SaveOutcomeAsync(record, ct);
    }

    /// <summary>Takes the lease on a due record and saves it before the plugin is called.</summary>
    /// <param name="record">The due record.</param>
    /// <param name="now">The moment the record was found due (UTC).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the caller holds the record and may call the plugin.</returns>
    private async Task<bool> ClaimAsync(AccountingEventRecord record, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            var claimed = record.Claim(now, _options.Value.AccountingSyncLease);
            await _context.SaveChangesAsync(ct);
            if (!claimed)
            {
                _logger.LogWarning(
                    "Accounting event record {RecordId} was abandoned by an earlier attempt; it was counted as failed.", record.Id);
            }

            return claimed;
        }
        catch (ConcurrencyConflictException)
        {
            // Another dispatcher claimed or changed the record between the read and this save, and delivers it.
            _context.DetachAll();
            _logger.LogInformation("Accounting event record {RecordId} was taken by another dispatcher.", record.Id);
            return false;
        }
    }

    /// <summary>Records a failed attempt on the claimed record and logs it.</summary>
    /// <param name="record">The claimed record.</param>
    /// <param name="errorCode">What went wrong, an <c>ACCOUNTING_*</c> code of <see cref="BillingErrors"/>.</param>
    /// <param name="exception">The exception behind it, or <see langword="null"/>; its text goes to the log only.</param>
    private void Fail(AccountingEventRecord record, string errorCode, Exception? exception)
    {
        record.MarkFailed(errorCode, _clock.UtcNow);
        _logger.LogWarning(
            exception,
            "Accounting event record {RecordId} failed with {ErrorCode} on attempt {Attempt} for plugin {PluginId}.",
            record.Id,
            errorCode,
            record.Attempts,
            record.PluginId);
    }

    /// <summary>
    /// Saves how the attempt ended. A save that fails is logged and the record stays claimed: its lease runs out and the
    /// attempt is then counted as failed, which is the same at-least-once delivery.
    /// </summary>
    /// <param name="record">The record with its outcome.</param>
    /// <param name="ct">The handler cancellation token.</param>
    /// <returns><see langword="true"/> when the plugin accepted the delivery and the outcome was saved.</returns>
    private async Task<bool> SaveOutcomeAsync(AccountingEventRecord record, CancellationToken ct)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return record.Status == AccountingEventStatus.Done;
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            _context.DetachAll();
            _logger.LogError(ex, "Accounting event record {RecordId} could not save the outcome of its attempt.", record.Id);
            return false;
        }
    }
}
