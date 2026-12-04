using System.Data.Common;
using Innovayse.Hostpanel.Application.Billing.Commands.DispatchAccountingEventsNow;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Infrastructure.Persistence;

/// <summary>
/// Writes the <see cref="AccountingEventRecord"/>s a billing document change owes the enabled accounting sync plugins in
/// the very save that makes the change, then kicks the dispatch once that save has committed. The same outbox as
/// <see cref="FulfilmentRecordInterceptor"/>, for every invoice and credit note rather than digital invoices only.
/// </summary>
/// <remarks>
/// <para>
/// What the save does is read from the change tracker, so every path that issues, edits, pays, cancels or refunds an
/// invoice, records a transaction on it, or issues or voids a credit note is covered in one place:
/// </para>
/// <list type="bullet">
/// <item>an invoice inserted not as a draft, or leaving draft: <see cref="AccountingEventKind.InvoiceIssued"/>;</item>
/// <item>an issued invoice whose dates, tax, credit or totals change, or whose lines are added, changed or removed: <see cref="AccountingEventKind.InvoiceUpdated"/>;</item>
/// <item>an added transaction of type Payment, Reversal or Refund: <see cref="AccountingEventKind.PaymentRecorded"/>, <see cref="AccountingEventKind.PaymentReversed"/>, <see cref="AccountingEventKind.Refunded"/>;</item>
/// <item>an invoice turning Paid: <see cref="AccountingEventKind.InvoicePaid"/>; turning Cancelled: <see cref="AccountingEventKind.InvoiceVoided"/>;</item>
/// <item>a credit note inserted issued, or leaving draft: <see cref="AccountingEventKind.CreditNoteIssued"/>; turning Applied: <see cref="AccountingEventKind.CreditNoteApplied"/>; turning Voided: <see cref="AccountingEventKind.CreditNoteVoided"/>.</item>
/// </list>
/// <para>
/// A save that deletes an invoice or a credit note first keeps that document's records
/// (<see cref="DeletedBillingDocumentKeeper"/>), whatever the domain event gate says, since that keeps data rather than
/// announcing anything; the delete then sets their foreign keys null instead of removing them. Only the asynchronous save
/// does this; a synchronous save that deletes a document with records fails on the records' check constraint, so an event
/// is never lost silently.
/// </para>
/// <para>
/// The records of one document are added in that order, so their ids keep the order the dispatcher delivers them in. A
/// record holds ids only. A record of a document or transaction inserted in the same save is bound to the temporary key
/// EF gave it; the insert then writes the real key into the record, through the record's foreign keys.
/// </para>
/// <para>
/// A save in a scope that discards domain events (<see cref="IDomainEventGate"/>: the demo reset, a bulk import) writes no
/// records, exactly as it announces nothing. With no accounting sync plugin enabled nothing is written. The kick after the
/// commit is best effort; the scheduled chain delivers whatever it misses. This interceptor must be registered after
/// <see cref="BillingDocumentVersionInterceptor"/>, whose stamp it reads as the version, and before
/// <see cref="AuditableEntityInterceptor"/>, so the records it adds are stamped on insert.
/// </para>
/// </remarks>
public sealed class AccountingEventRecordInterceptor : SaveChangesInterceptor, IDbTransactionInterceptor
{
    /// <summary>The scope's provider; the plugin resolver and the bus are resolved lazily so building the context never builds them.</summary>
    private readonly IServiceProvider _services;

    /// <summary>Tells whether this scope asked for its domain events, and so these records, to be discarded.</summary>
    private readonly IDomainEventGate _gate;

    /// <summary>The clock the records are due from.</summary>
    private readonly IClock _clock;

    /// <summary>Records a kick that failed after the data was already committed.</summary>
    private readonly ILogger<AccountingEventRecordInterceptor> _logger;

    /// <summary>Whether records were written by a save and the dispatch has not been kicked for them yet.</summary>
    private bool _kickPending;

    /// <summary>Initializes a new instance of the <see cref="AccountingEventRecordInterceptor"/> class.</summary>
    /// <param name="services">The scope's provider; the plugin resolver and the bus are resolved lazily.</param>
    /// <param name="gate">Tells whether this scope asked for its domain events to be discarded.</param>
    /// <param name="clock">The clock the records are due from.</param>
    /// <param name="logger">Records a kick that failed after the data was already committed.</param>
    public AccountingEventRecordInterceptor(
        IServiceProvider services, IDomainEventGate gate, IClock clock, ILogger<AccountingEventRecordInterceptor> logger)
    {
        _services = services;
        _gate = gate;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is null)
        {
            return result;
        }

        await KeepRecordsOfDeletedDocumentsAsync(eventData.Context, cancellationToken);
        if (_gate.IsSuppressed)
        {
            return result;
        }

        var owed = FindOwed(eventData.Context);
        if (owed.Count == 0)
        {
            return result;
        }

        // Ids only: building a plugin inside SaveChanges would run plugin code on every invoice and credit note save.
        var pluginIds = await _services.GetRequiredService<IAccountingSyncPluginResolver>()
            .ListActiveIdsAsync(cancellationToken);
        if (pluginIds.Count == 0)
        {
            return result;
        }

        var now = _clock.UtcNow;
        foreach (var change in owed)
        {
            foreach (var pluginId in pluginIds)
            {
                var record = change.ToRecord(pluginId, now);
                var entry = eventData.Context.Set<AccountingEventRecord>().Add(record);
                BindTemporaryKeys(entry, change);
                _kickPending = true;
            }
        }

        return result;
    }

    /// <inheritdoc/>
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        // Inside an explicit transaction nothing has committed yet: its commit kicks, its rollback forgets.
        if (_kickPending && eventData.Context?.Database.CurrentTransaction is null)
        {
            await KickAsync();
        }

        return result;
    }

    /// <inheritdoc/>
    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context?.Database.CurrentTransaction is null)
        {
            _kickPending = false;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        // A transaction disposed without commit or rollback reports neither; whatever it held never committed.
        _kickPending = false;
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public async Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (_kickPending)
        {
            await KickAsync();
        }
    }

    /// <inheritdoc/>
    public Task TransactionRolledBackAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        _kickPending = false;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData)
    {
        _kickPending = false;
    }

    /// <inheritdoc/>
    public Task TransactionFailedAsync(
        DbTransaction transaction,
        TransactionErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        _kickPending = false;
        return Task.CompletedTask;
    }

    /// <summary>Keeps the records of every invoice and credit note the save deletes, before the delete is written.</summary>
    /// <param name="context">The context that is about to save.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the records are kept.</returns>
    private async Task KeepRecordsOfDeletedDocumentsAsync(DbContext context, CancellationToken ct)
    {
        var invoiceIds = context.ChangeTracker.Entries<Invoice>()
            .Where(e => e.State == EntityState.Deleted)
            .Select(e => e.Property(i => i.Id).CurrentValue)
            .ToList();
        var noteIds = context.ChangeTracker.Entries<CreditNote>()
            .Where(e => e.State == EntityState.Deleted)
            .Select(e => e.Property(n => n.Id).CurrentValue)
            .ToList();
        if (invoiceIds.Count == 0 && noteIds.Count == 0)
        {
            return;
        }

        await _services.GetRequiredService<DeletedBillingDocumentKeeper>().KeepAsync(invoiceIds, noteIds, ct);
    }

    /// <summary>Finds every billing document change the save makes that a ledger must hear about, in the order of the remarks.</summary>
    /// <param name="context">The context that is about to save.</param>
    /// <returns>The changes, grouped by document in change tracker order.</returns>
    internal static List<OwedChange> FindOwed(DbContext context)
    {
        var owed = new List<OwedChange>();

        var changedLines = context.ChangeTracker.Entries<InvoiceItem>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => e.Property(i => i.InvoiceId).CurrentValue)
            .ToHashSet();
        var transactions = context.ChangeTracker.Entries<InvoiceTransaction>()
            .Where(e => e.State == EntityState.Added)
            .ToList();

        var seenInvoices = new HashSet<int>();
        foreach (var entry in context.ChangeTracker.Entries<Invoice>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            var id = entry.Property(i => i.Id);
            seenInvoices.Add(id.CurrentValue);
            owed.AddRange(InvoiceChanges(entry, changedLines.Contains(id.CurrentValue), transactions));
        }

        // A transaction added to an invoice that is not tracked (or not changed) still reaches the ledger.
        foreach (var transaction in transactions)
        {
            var invoiceId = transaction.Property(t => t.InvoiceId).CurrentValue;
            if (!seenInvoices.Contains(invoiceId) && TransactionChange(transaction, invoiceId, 0L) is { } change)
            {
                owed.Add(change);
            }
        }

        foreach (var entry in context.ChangeTracker.Entries<CreditNote>())
        {
            owed.AddRange(CreditNoteChanges(entry));
        }

        return owed;
    }

    /// <summary>The changes of one invoice the save inserts or modifies, and of the transactions it adds to it.</summary>
    /// <param name="entry">The tracked invoice, Added or Modified.</param>
    /// <param name="linesChanged">Whether the save adds, changes or removes a line of the invoice.</param>
    /// <param name="transactions">Every transaction the save adds.</param>
    /// <returns>The invoice's changes, in delivery order.</returns>
    private static IEnumerable<OwedChange> InvoiceChanges(
        EntityEntry<Invoice> entry, bool linesChanged, List<EntityEntry<InvoiceTransaction>> transactions)
    {
        var id = entry.Property(i => i.Id);
        var status = entry.Property(i => i.Status);
        var version = entry.Property(i => i.UpdatedAt).CurrentValue.UtcTicks;
        var isNew = entry.State == EntityState.Added;
        var wasDraft = isNew || status.OriginalValue == InvoiceStatus.Draft;
        if (status.CurrentValue == InvoiceStatus.Draft)
        {
            yield break;
        }

        if (wasDraft)
        {
            yield return OwedChange.ForInvoice(id, AccountingEventKind.InvoiceIssued, version);
        }
        else if (linesChanged || Changed(entry, i => i.InvoiceDate) || Changed(entry, i => i.DueDate)
            || Changed(entry, i => i.SubTotal) || Changed(entry, i => i.TaxRate) || Changed(entry, i => i.Tax)
            || Changed(entry, i => i.Credit) || Changed(entry, i => i.Total) || Changed(entry, i => i.ReverseCharge))
        {
            yield return OwedChange.ForInvoice(id, AccountingEventKind.InvoiceUpdated, version);
        }

        var ownTransactions = transactions
            .Where(t => t.Property(x => x.InvoiceId).CurrentValue == id.CurrentValue)
            .OrderBy(t => t.Entity.Date)
            .ToList();
        foreach (var transaction in ownTransactions.Where(t => t.Entity.Type != InvoiceTransactionType.Refund))
        {
            if (TransactionChange(transaction, id.CurrentValue, version, id.IsTemporary) is { } change)
            {
                yield return change;
            }
        }

        if (status.CurrentValue == InvoiceStatus.Paid && (wasDraft || status.OriginalValue != InvoiceStatus.Paid))
        {
            yield return OwedChange.ForInvoice(id, AccountingEventKind.InvoicePaid, version);
        }

        foreach (var transaction in ownTransactions.Where(t => t.Entity.Type == InvoiceTransactionType.Refund))
        {
            if (TransactionChange(transaction, id.CurrentValue, version, id.IsTemporary) is { } change)
            {
                yield return change;
            }
        }

        if (status.CurrentValue == InvoiceStatus.Cancelled && (wasDraft || status.OriginalValue != InvoiceStatus.Cancelled))
        {
            yield return OwedChange.ForInvoice(id, AccountingEventKind.InvoiceVoided, version);
        }
    }

    /// <summary>The change an added transaction stands for, or none for a transaction a ledger does not book (credit).</summary>
    /// <param name="entry">The added transaction.</param>
    /// <param name="invoiceId">The invoice's key, possibly temporary.</param>
    /// <param name="version">The version the save gives the invoice; <c>0</c> when the invoice is not tracked.</param>
    /// <param name="invoiceIdIsTemporary">Whether <paramref name="invoiceId"/> is a temporary key.</param>
    /// <returns>The change, or <see langword="null"/>.</returns>
    private static OwedChange? TransactionChange(
        EntityEntry<InvoiceTransaction> entry, int invoiceId, long version, bool invoiceIdIsTemporary = false)
    {
        AccountingEventKind? kind = entry.Entity.Type switch
        {
            InvoiceTransactionType.Payment => AccountingEventKind.PaymentRecorded,
            InvoiceTransactionType.Reversal => AccountingEventKind.PaymentReversed,
            InvoiceTransactionType.Refund => AccountingEventKind.Refunded,
            _ => null,
        };
        if (kind is null)
        {
            return null;
        }

        var transactionId = entry.Property(t => t.Id);
        return new OwedChange(
            kind.Value,
            invoiceId,
            invoiceIdIsTemporary,
            null,
            false,
            transactionId.CurrentValue,
            transactionId.IsTemporary,
            version);
    }

    /// <summary>The changes of one credit note the save inserts or modifies.</summary>
    /// <param name="entry">The tracked credit note.</param>
    /// <returns>The note's changes, in delivery order.</returns>
    private static IEnumerable<OwedChange> CreditNoteChanges(EntityEntry<CreditNote> entry)
    {
        if (entry.State is not (EntityState.Added or EntityState.Modified))
        {
            yield break;
        }

        var id = entry.Property(n => n.Id);
        var status = entry.Property(n => n.Status);
        var version = entry.Property(n => n.UpdatedAt).CurrentValue.UtcTicks;
        var wasDraft = entry.State == EntityState.Added || status.OriginalValue == CreditNoteStatus.Draft;
        if (status.CurrentValue == CreditNoteStatus.Draft)
        {
            yield break;
        }

        if (wasDraft)
        {
            yield return new OwedChange(
                AccountingEventKind.CreditNoteIssued, null, false, id.CurrentValue, id.IsTemporary, null, false, version);
        }

        if (status.CurrentValue == CreditNoteStatus.Applied && (wasDraft || status.OriginalValue != CreditNoteStatus.Applied))
        {
            yield return new OwedChange(
                AccountingEventKind.CreditNoteApplied, null, false, id.CurrentValue, id.IsTemporary, null, false, version);
        }

        if (status.CurrentValue == CreditNoteStatus.Voided && (wasDraft || status.OriginalValue != CreditNoteStatus.Voided))
        {
            yield return new OwedChange(
                AccountingEventKind.CreditNoteVoided, null, false, id.CurrentValue, id.IsTemporary, null, false, version);
        }
    }

    /// <summary>Tells whether the save changes the value of one invoice property.</summary>
    /// <typeparam name="T">The property type.</typeparam>
    /// <param name="entry">The tracked invoice.</param>
    /// <param name="property">The property.</param>
    /// <returns><see langword="true"/> when the value differs from the one loaded.</returns>
    private static bool Changed<T>(EntityEntry<Invoice> entry, System.Linq.Expressions.Expression<Func<Invoice, T>> property)
    {
        var value = entry.Property(property);
        return value.IsModified && !EqualityComparer<T>.Default.Equals(value.OriginalValue, value.CurrentValue);
    }

    /// <summary>
    /// Marks the record's foreign keys that hold a temporary key as temporary, so the insert of the document or transaction
    /// writes the real key into the record instead of the placeholder.
    /// </summary>
    /// <param name="entry">The added record.</param>
    /// <param name="change">The change the record stands for.</param>
    private static void BindTemporaryKeys(EntityEntry<AccountingEventRecord> entry, OwedChange change)
    {
        if (change.InvoiceIdIsTemporary)
        {
            entry.Property(r => r.InvoiceId).IsTemporary = true;
        }

        if (change.CreditNoteIdIsTemporary)
        {
            entry.Property(r => r.CreditNoteId).IsTemporary = true;
        }

        if (change.TransactionIdIsTemporary)
        {
            entry.Property(r => r.InvoiceTransactionId).IsTemporary = true;
        }
    }

    /// <summary>Starts one extra dispatch pass for the records that just committed; best effort.</summary>
    /// <returns>A task that completes once the command has been handed to the bus or the failure logged.</returns>
    private async Task KickAsync()
    {
        _kickPending = false;
        try
        {
            await _services.GetRequiredService<IMessageBus>().PublishAsync(new DispatchAccountingEventsNowCommand());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The records are saved; the scheduled chain delivers them, so a lost kick only costs time.
            _logger.LogWarning(ex, "Kicking the accounting sync dispatch failed after the save committed");
        }
    }

    /// <summary>One change a ledger must hear about, by ids that may still be temporary.</summary>
    /// <param name="Kind">What happened.</param>
    /// <param name="InvoiceId">The invoice, or <see langword="null"/> for a credit note change.</param>
    /// <param name="InvoiceIdIsTemporary">Whether <paramref name="InvoiceId"/> is a temporary key.</param>
    /// <param name="CreditNoteId">The credit note, or <see langword="null"/> for an invoice change.</param>
    /// <param name="CreditNoteIdIsTemporary">Whether <paramref name="CreditNoteId"/> is a temporary key.</param>
    /// <param name="TransactionId">The transaction of an entry change, or <see langword="null"/>.</param>
    /// <param name="TransactionIdIsTemporary">Whether <paramref name="TransactionId"/> is a temporary key.</param>
    /// <param name="Version">The version the save gives the document.</param>
    internal sealed record OwedChange(
        AccountingEventKind Kind,
        int? InvoiceId,
        bool InvoiceIdIsTemporary,
        int? CreditNoteId,
        bool CreditNoteIdIsTemporary,
        int? TransactionId,
        bool TransactionIdIsTemporary,
        long Version)
    {
        /// <summary>A change of an invoice itself.</summary>
        /// <param name="id">The invoice's key property.</param>
        /// <param name="kind">What happened.</param>
        /// <param name="version">The version the save gives the invoice.</param>
        /// <returns>The change.</returns>
        public static OwedChange ForInvoice(PropertyEntry<Invoice, int> id, AccountingEventKind kind, long version) =>
            new(kind, id.CurrentValue, id.IsTemporary, null, false, null, false, version);

        /// <summary>Builds the record of this change for one plugin.</summary>
        /// <param name="pluginId">The plugin to tell.</param>
        /// <param name="now">The current moment (UTC).</param>
        /// <returns>The new, unsaved record.</returns>
        public AccountingEventRecord ToRecord(string pluginId, DateTimeOffset now)
        {
            if (CreditNoteId is { } noteId)
            {
                return AccountingEventRecord.ForCreditNote(pluginId, noteId, Kind, Version, now);
            }

            return TransactionId is { } transactionId
                ? AccountingEventRecord.ForTransaction(pluginId, InvoiceId!.Value, transactionId, Kind, Version, now)
                : AccountingEventRecord.ForInvoice(pluginId, InvoiceId!.Value, Kind, Version, now);
        }
    }
}
