using System.Globalization;
using System.Linq.Expressions;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing;

/// <summary>
/// One accounting plugin to be told one change of one billing document (an invoice or a credit note), and how far that
/// delivery has got. Written in the same save as the change it reports, so whether a ledger hears about it never depends
/// on the process surviving after the save. Stored in the <c>AccountingEventRecords</c> table.
/// </summary>
/// <remarks>
/// <para>
/// The record holds ids only: the document, the transaction of a payment, reversal or refund, and the document version the
/// change produced. Nothing personal is copied into it; the dispatcher reads the document as it stands when it delivers.
/// </para>
/// <para>
/// Delivery is at least once, with the same claim, lease and back-off as <see cref="FulfilmentRecord"/>: a dispatcher
/// <see cref="Claim"/>s a due record, calls the plugin, then records <see cref="MarkDone"/> or <see cref="MarkFailed"/>.
/// Plugins are idempotent on <see cref="IdempotencyKey"/>, which is built from the ids alone and so never changes.
/// </para>
/// <para>
/// The id is the order of the changes (inside one save, <see cref="DeliveryRank"/> first): for one plugin, a record waits
/// while an earlier record of the same document is not done, so the events of one document arrive in the order they happened. A record that failed for good holds the later
/// ones back until an administrator <see cref="Retry"/>s it.
/// </para>
/// <para>
/// Deleting a document (only a draft or cancelled invoice can be) never takes its records with it. In the save that deletes
/// it, every record of the document is kept by <see cref="KeepForDeletedDocument"/>: its ids move to the <c>Deleted*</c>
/// columns (the delete then sets the foreign keys null), and a record not yet delivered also keeps a snapshot of the
/// document as its plugin would have read it, so a voided invoice is still told to the ledger after it is gone. The
/// snapshot holds the client's billing identity, so it is dropped as soon as the record is delivered.
/// </para>
/// </remarks>
public sealed class AccountingEventRecord : BaseEntity, IAggregateRoot
{
    /// <summary>How many attempts a record gets before it fails for good.</summary>
    public const int MaxAttempts = 8;

    /// <summary>The longest error code <see cref="LastErrorCode"/> may hold, in characters.</summary>
    public const int ErrorCodeMaxLength = 100;

    /// <summary>The wait after the first failed attempt; each further failure doubles it.</summary>
    public static readonly TimeSpan InitialBackoff = TimeSpan.FromSeconds(30);

    /// <summary>The longest wait between two attempts, however many have failed.</summary>
    public static readonly TimeSpan MaxBackoff = TimeSpan.FromHours(1);

    /// <summary>Gets the id of the accounting plugin to tell, as the plugin declares it.</summary>
    public string PluginId { get; private set; } = string.Empty;

    /// <summary>Gets what happened to the document.</summary>
    public AccountingEventKind Kind { get; private set; }

    /// <summary>
    /// Gets the invoice the event is about while it exists, or <see langword="null"/> for a credit note event or once the
    /// invoice is deleted (<see cref="DeletedInvoiceId"/> then holds it).
    /// </summary>
    public int? InvoiceId { get; private set; }

    /// <summary>
    /// Gets the credit note the event is about while it exists, or <see langword="null"/> for an invoice event or once the
    /// note is deleted (<see cref="DeletedCreditNoteId"/> then holds it).
    /// </summary>
    public int? CreditNoteId { get; private set; }

    /// <summary>Gets the invoice the event was about once that invoice is deleted, otherwise <see langword="null"/>.</summary>
    public int? DeletedInvoiceId { get; private set; }

    /// <summary>Gets the credit note the event was about once that note is deleted, otherwise <see langword="null"/>.</summary>
    public int? DeletedCreditNoteId { get; private set; }

    /// <summary>Gets the transaction the event named once its document is deleted, otherwise <see langword="null"/>.</summary>
    public int? DeletedInvoiceTransactionId { get; private set; }

    /// <summary>
    /// Gets the document as the record's plugin would have read it when it was deleted, serialized by the application
    /// layer, for a record not yet delivered when its document was deleted; otherwise <see langword="null"/>. Cleared once
    /// the record is delivered.
    /// </summary>
    public string? DocumentSnapshot { get; private set; }

    /// <summary>
    /// Gets the invoice transaction of a <see cref="AccountingEventKind.PaymentRecorded"/>,
    /// <see cref="AccountingEventKind.PaymentReversed"/> or <see cref="AccountingEventKind.Refunded"/> event, otherwise
    /// <see langword="null"/>.
    /// </summary>
    public int? InvoiceTransactionId { get; private set; }

    /// <summary>
    /// Gets the version the change gave the document (the ticks of its <c>UpdatedAt</c> stamp), which tells two changes of
    /// the same kind apart in <see cref="IdempotencyKey"/>.
    /// </summary>
    public long DocumentVersion { get; private set; }

    /// <summary>Gets where the delivery stands.</summary>
    public AccountingEventStatus Status { get; private set; }

    /// <summary>Gets how many attempts have been started since the record was created.</summary>
    public int Attempts { get; private set; }

    /// <summary>
    /// Gets when the record is next due (UTC): the earliest start of the next attempt while Pending, the end of the current
    /// claim while Processing. Not read once the record is Done or Failed.
    /// </summary>
    public DateTimeOffset NextAttemptAt { get; private set; }

    /// <summary>
    /// Gets the code of the latest failed attempt (one of the <c>ACCOUNTING_*</c> codes of <see cref="BillingErrors"/>), or
    /// <see langword="null"/> when none failed or the delivery succeeded. A plugin's own error text is only logged.
    /// </summary>
    public string? LastErrorCode { get; private set; }

    /// <summary>Gets when the plugin accepted the delivery (UTC), or <see langword="null"/> until it has.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Gets when the record was written (UTC), which is when the change happened; stamped on insert by the persistence interceptor.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets the invoice the event is about, whether it still exists or was deleted.</summary>
    public int? SubjectInvoiceId => InvoiceId ?? DeletedInvoiceId;

    /// <summary>Gets the credit note the event is about, whether it still exists or was deleted.</summary>
    public int? SubjectCreditNoteId => CreditNoteId ?? DeletedCreditNoteId;

    /// <summary>Gets the transaction the event names, whether its document still exists or was deleted.</summary>
    public int? SubjectTransactionId => InvoiceTransactionId ?? DeletedInvoiceTransactionId;

    /// <summary>
    /// Gets where the event stands among the events one save wrote for one document: issue, update, payment or reversal,
    /// paid, refund, then void. The order the changes happened in. The database inserts a record bound to a transaction of
    /// the save after the records that are not, so the id alone does not keep this order inside one save, and the dispatcher
    /// holds a record back by this rank first (and then the id) among the records of one save (the same non-zero
    /// <see cref="DocumentVersion"/>). The dispatcher's query spells the same ranks out, since a query cannot call this.
    /// </summary>
    public int DeliveryRank => Kind switch
    {
        AccountingEventKind.InvoiceIssued or AccountingEventKind.CreditNoteIssued => 0,
        AccountingEventKind.InvoiceUpdated => 1,
        AccountingEventKind.PaymentRecorded or AccountingEventKind.PaymentReversed => 2,
        AccountingEventKind.InvoicePaid or AccountingEventKind.CreditNoteApplied => 3,
        AccountingEventKind.Refunded => 4,
        _ => 5,
    };

    /// <summary>Gets whether the event is about a credit note rather than an invoice.</summary>
    public bool IsCreditNoteEvent => SubjectCreditNoteId is not null;

    /// <summary>Gets whether the document the event is about has been deleted.</summary>
    public bool IsDocumentDeleted => DeletedInvoiceId is not null || DeletedCreditNoteId is not null;

    /// <summary>
    /// Gets the key a plugin is idempotent on, built from host ids only: <c>billing:invoice:{id}:{change}</c> or
    /// <c>billing:creditnote:{id}:{change}</c>, where the change names the transaction of a payment, reversal or refund and
    /// the document version of a change that may happen more than once. Read once the record is saved; before that the
    /// ids may still be temporary.
    /// </summary>
    public string IdempotencyKey => Kind switch
    {
        AccountingEventKind.InvoiceIssued => $"billing:invoice:{Format(SubjectInvoiceId)}:issued",
        AccountingEventKind.InvoiceUpdated => $"billing:invoice:{Format(SubjectInvoiceId)}:updated:{Format(DocumentVersion)}",
        AccountingEventKind.InvoicePaid => $"billing:invoice:{Format(SubjectInvoiceId)}:paid:{Format(DocumentVersion)}",
        AccountingEventKind.InvoiceVoided => $"billing:invoice:{Format(SubjectInvoiceId)}:voided:{Format(DocumentVersion)}",
        AccountingEventKind.PaymentRecorded => $"billing:invoice:{Format(SubjectInvoiceId)}:payment:{Format(SubjectTransactionId)}",
        AccountingEventKind.PaymentReversed => $"billing:invoice:{Format(SubjectInvoiceId)}:reversal:{Format(SubjectTransactionId)}",
        AccountingEventKind.Refunded => $"billing:invoice:{Format(SubjectInvoiceId)}:refund:{Format(SubjectTransactionId)}",
        AccountingEventKind.CreditNoteIssued => $"billing:creditnote:{Format(SubjectCreditNoteId)}:issued",
        AccountingEventKind.CreditNoteVoided => $"billing:creditnote:{Format(SubjectCreditNoteId)}:voided",
        AccountingEventKind.CreditNoteApplied => $"billing:creditnote:{Format(SubjectCreditNoteId)}:applied",
        _ => throw new InvalidOperationException($"An accounting event of kind {Kind} has no idempotency key."),
    };

    /// <summary>
    /// Gets the filter for the records a dispatcher may claim at <paramref name="now"/>: pending ones whose back-off is over,
    /// and running ones whose claim has expired. The query form of <see cref="IsDue"/>.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns>The filter expression.</returns>
    public static Expression<Func<AccountingEventRecord, bool>> DueFilter(DateTimeOffset now) =>
        r => (r.Status == AccountingEventStatus.Pending || r.Status == AccountingEventStatus.Processing) && r.NextAttemptAt <= now;

    /// <summary>Gets whether a dispatcher may <see cref="Claim"/> the record at <paramref name="now"/>; the same rule as <see cref="DueFilter"/>.</summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns><see langword="true"/> when the record is due.</returns>
    public bool IsDue(DateTimeOffset now) =>
        (Status is AccountingEventStatus.Pending or AccountingEventStatus.Processing) && NextAttemptAt <= now;

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private AccountingEventRecord() { }

    /// <summary>Creates a pending record of a change of an invoice itself (issued, updated, paid or voided), due at once.</summary>
    /// <param name="pluginId">The accounting plugin to tell.</param>
    /// <param name="invoiceId">The invoice; it may be the temporary key of an invoice inserted in the same save.</param>
    /// <param name="kind">What happened.</param>
    /// <param name="documentVersion">The version the change gave the invoice.</param>
    /// <param name="now">The current moment (UTC); the record is due from it.</param>
    /// <returns>A new, unsaved record.</returns>
    /// <exception cref="ArgumentException"><paramref name="pluginId"/> is blank, or <paramref name="kind"/> is not a change of an invoice itself.</exception>
    public static AccountingEventRecord ForInvoice(
        string pluginId, int invoiceId, AccountingEventKind kind, long documentVersion, DateTimeOffset now)
    {
        if (kind is not (AccountingEventKind.InvoiceIssued or AccountingEventKind.InvoiceUpdated
            or AccountingEventKind.InvoicePaid or AccountingEventKind.InvoiceVoided))
        {
            throw new ArgumentException($"{kind} is not a change of an invoice itself.", nameof(kind));
        }

        return New(pluginId, kind, invoiceId, null, null, documentVersion, now);
    }

    /// <summary>Creates a pending record of a payment, reversal or refund recorded against an invoice, due at once.</summary>
    /// <param name="pluginId">The accounting plugin to tell.</param>
    /// <param name="invoiceId">The invoice; it may be a temporary key.</param>
    /// <param name="invoiceTransactionId">The transaction; it may be the temporary key of one inserted in the same save.</param>
    /// <param name="kind">What the transaction is.</param>
    /// <param name="documentVersion">The version the change gave the invoice.</param>
    /// <param name="now">The current moment (UTC); the record is due from it.</param>
    /// <returns>A new, unsaved record.</returns>
    /// <exception cref="ArgumentException"><paramref name="pluginId"/> is blank, or <paramref name="kind"/> is not about a transaction.</exception>
    public static AccountingEventRecord ForTransaction(
        string pluginId, int invoiceId, int invoiceTransactionId, AccountingEventKind kind, long documentVersion, DateTimeOffset now)
    {
        if (kind is not (AccountingEventKind.PaymentRecorded or AccountingEventKind.PaymentReversed or AccountingEventKind.Refunded))
        {
            throw new ArgumentException($"{kind} is not about an invoice transaction.", nameof(kind));
        }

        return New(pluginId, kind, invoiceId, null, invoiceTransactionId, documentVersion, now);
    }

    /// <summary>Creates a pending record of a change of a credit note, due at once.</summary>
    /// <param name="pluginId">The accounting plugin to tell.</param>
    /// <param name="creditNoteId">The credit note; it may be the temporary key of one inserted in the same save.</param>
    /// <param name="kind">What happened.</param>
    /// <param name="documentVersion">The version the change gave the credit note.</param>
    /// <param name="now">The current moment (UTC); the record is due from it.</param>
    /// <returns>A new, unsaved record.</returns>
    /// <exception cref="ArgumentException"><paramref name="pluginId"/> is blank, or <paramref name="kind"/> is not about a credit note.</exception>
    public static AccountingEventRecord ForCreditNote(
        string pluginId, int creditNoteId, AccountingEventKind kind, long documentVersion, DateTimeOffset now)
    {
        if (kind is not (AccountingEventKind.CreditNoteIssued or AccountingEventKind.CreditNoteVoided
            or AccountingEventKind.CreditNoteApplied))
        {
            throw new ArgumentException($"{kind} is not a change of a credit note.", nameof(kind));
        }

        return New(pluginId, kind, null, creditNoteId, null, documentVersion, now);
    }

    /// <summary>
    /// How long to wait after a number of failed attempts: <see cref="InitialBackoff"/> after the first, doubling with each
    /// further one, never more than <see cref="MaxBackoff"/>.
    /// </summary>
    /// <param name="failedAttempts">How many attempts have failed so far; at least one.</param>
    /// <returns>The wait before the next attempt.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="failedAttempts"/> is less than one.</exception>
    public static TimeSpan BackoffAfter(int failedAttempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempts, 1);

        // Compared before multiplying, so the doubling stops at the cap instead of overflowing.
        var wait = InitialBackoff;
        for (var i = 1; i < failedAttempts && wait < MaxBackoff; i++)
        {
            wait *= 2;
        }

        return wait < MaxBackoff ? wait : MaxBackoff;
    }

    /// <summary>
    /// Claims a due record for one attempt: it turns Processing until <paramref name="now"/> plus <paramref name="lease"/>,
    /// and the attempt is counted. A record whose previous claim expired without an answer is not claimed: that silent
    /// attempt is recorded as failed first (<see cref="BillingErrors.AccountingAttemptAbandoned"/>).
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long the claim holds before another dispatcher may take the record over.</param>
    /// <returns>
    /// <see langword="true"/> when the caller now holds the record and calls the plugin; <see langword="false"/> when an
    /// abandoned attempt was recorded instead, which the caller saves without calling the plugin.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lease"/> is not positive.</exception>
    /// <exception cref="InvalidOperationException">The record is not due (<see cref="IsDue"/>).</exception>
    public bool Claim(DateTimeOffset now, TimeSpan lease)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lease, TimeSpan.Zero);

        if (!IsDue(now))
        {
            throw new InvalidOperationException($"An accounting event record in status {Status} is not due at {now:O}.");
        }

        if (Status == AccountingEventStatus.Processing)
        {
            RecordFailure(BillingErrors.AccountingAttemptAbandoned, now);
            return false;
        }

        Status = AccountingEventStatus.Processing;
        Attempts++;
        NextAttemptAt = now + lease;
        return true;
    }

    /// <summary>
    /// Records that the plugin accepted the delivery, and drops the snapshot of a deleted document, which is no longer
    /// needed. Nothing else happens to the record after this.
    /// </summary>
    /// <param name="now">When the plugin answered (UTC).</param>
    /// <exception cref="InvalidOperationException">The record is not claimed (Processing).</exception>
    public void MarkDone(DateTimeOffset now)
    {
        EnsureProcessing();

        Status = AccountingEventStatus.Done;
        CompletedAt = now;
        LastErrorCode = null;
        DocumentSnapshot = null;
    }

    /// <summary>
    /// Gives a record that failed for good a fresh set of attempts, due at once: an administrator fixed what made it fail
    /// (the plugin's settings, the ledger's side) and asks for it to be delivered again. The latest error code stays until
    /// the next attempt ends.
    /// </summary>
    /// <param name="now">The current moment (UTC); the record is due from it.</param>
    /// <exception cref="InvalidOperationException">The record is not Failed.</exception>
    public void Retry(DateTimeOffset now)
    {
        if (Status != AccountingEventStatus.Failed)
        {
            throw new InvalidOperationException(
                $"Only a failed accounting event record can be retried; current status is {Status}.");
        }

        Status = AccountingEventStatus.Pending;
        Attempts = 0;
        NextAttemptAt = now;
    }

    /// <summary>
    /// Keeps the record when its document is deleted, in the save that deletes it: its ids move to the <c>Deleted*</c>
    /// properties, so its idempotency key and its place in the order of its document stay the same once the delete sets
    /// the foreign keys null, and a record not yet delivered keeps <paramref name="documentSnapshot"/> to be delivered from.
    /// </summary>
    /// <param name="documentSnapshot">
    /// The document as the record's plugin would read it now, serialized; required unless the record is Done, ignored for
    /// a Done record.
    /// </param>
    /// <exception cref="InvalidOperationException">The record's document was already deleted, or the record names none.</exception>
    /// <exception cref="ArgumentException">A record not yet Done is given no snapshot.</exception>
    public void KeepForDeletedDocument(string? documentSnapshot)
    {
        if (IsDocumentDeleted)
        {
            throw new InvalidOperationException("The document of this accounting event record was already deleted.");
        }

        if (InvoiceId is null && CreditNoteId is null)
        {
            throw new InvalidOperationException("The accounting event record names no document to keep.");
        }

        if (Status != AccountingEventStatus.Done)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(documentSnapshot);
            DocumentSnapshot = documentSnapshot;
        }

        DeletedInvoiceId = InvoiceId;
        DeletedCreditNoteId = CreditNoteId;
        DeletedInvoiceTransactionId = InvoiceTransactionId;
    }

    /// <summary>
    /// Records that the claimed attempt failed. While attempts remain the record goes back to Pending and is due again after
    /// <see cref="BackoffAfter"/>; after the <see cref="MaxAttempts"/>-th it is Failed.
    /// </summary>
    /// <param name="errorCode">What went wrong, as an <c>ACCOUNTING_*</c> code of <see cref="BillingErrors"/>.</param>
    /// <param name="now">When the attempt failed (UTC).</param>
    /// <exception cref="InvalidOperationException">The record is not claimed (Processing).</exception>
    /// <exception cref="ArgumentException"><paramref name="errorCode"/> is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="errorCode"/> is longer than <see cref="ErrorCodeMaxLength"/>.</exception>
    public void MarkFailed(string errorCode, DateTimeOffset now)
    {
        EnsureProcessing();
        RecordFailure(errorCode, now);
    }

    /// <summary>Builds a pending record; only the factories call it, after checking the kind.</summary>
    /// <param name="pluginId">The accounting plugin to tell.</param>
    /// <param name="kind">What happened.</param>
    /// <param name="invoiceId">The invoice, or <see langword="null"/>.</param>
    /// <param name="creditNoteId">The credit note, or <see langword="null"/>.</param>
    /// <param name="invoiceTransactionId">The transaction, or <see langword="null"/>.</param>
    /// <param name="documentVersion">The version the change gave the document.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns>A new, unsaved record.</returns>
    /// <exception cref="ArgumentException"><paramref name="pluginId"/> is blank.</exception>
    private static AccountingEventRecord New(
        string pluginId,
        AccountingEventKind kind,
        int? invoiceId,
        int? creditNoteId,
        int? invoiceTransactionId,
        long documentVersion,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);

        return new AccountingEventRecord
        {
            PluginId = pluginId,
            Kind = kind,
            InvoiceId = invoiceId,
            CreditNoteId = creditNoteId,
            InvoiceTransactionId = invoiceTransactionId,
            DocumentVersion = documentVersion,
            Status = AccountingEventStatus.Pending,
            NextAttemptAt = now,
        };
    }

    /// <summary>Formats an id or version for <see cref="IdempotencyKey"/>, culture invariant.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The digits.</returns>
    private static string Format(long? value) => (value ?? 0).ToString(CultureInfo.InvariantCulture);

    /// <summary>Records a failed attempt: the error code, then the back-off or, after the last attempt, the final failure.</summary>
    /// <param name="errorCode">What went wrong.</param>
    /// <param name="now">When the attempt failed (UTC).</param>
    /// <exception cref="ArgumentException"><paramref name="errorCode"/> is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="errorCode"/> is longer than <see cref="ErrorCodeMaxLength"/>.</exception>
    private void RecordFailure(string errorCode, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(errorCode.Length, ErrorCodeMaxLength);

        LastErrorCode = errorCode;
        if (Attempts >= MaxAttempts)
        {
            Status = AccountingEventStatus.Failed;
            return;
        }

        Status = AccountingEventStatus.Pending;
        NextAttemptAt = now + BackoffAfter(Attempts);
    }

    /// <summary>Refuses an outcome for a record no dispatcher holds.</summary>
    /// <exception cref="InvalidOperationException">The record is not Processing.</exception>
    private void EnsureProcessing()
    {
        if (Status != AccountingEventStatus.Processing)
        {
            throw new InvalidOperationException(
                $"Only a claimed (Processing) accounting event record can take an outcome; current status is {Status}.");
        }
    }
}
