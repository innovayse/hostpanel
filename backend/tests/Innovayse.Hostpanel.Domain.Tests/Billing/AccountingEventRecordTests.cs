using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Billing;

/// <summary>
/// The <see cref="AccountingEventRecord"/>: each factory takes only its own kinds, the idempotency key is built from ids
/// alone and stays the same for the same ids, and the claim, back-off and final failure follow the outbox rules.
/// </summary>
public sealed class AccountingEventRecordTests
{
    /// <summary>The fixed moment these tests treat as the present.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The claim lease every test dispatcher takes.</summary>
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    /// <summary>Every kind has its key, built from the document, transaction and version ids only.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="expected">The key it must carry.</param>
    [Theory]
    [InlineData(AccountingEventKind.InvoiceIssued, "billing:invoice:7:issued")]
    [InlineData(AccountingEventKind.InvoiceUpdated, "billing:invoice:7:updated:638000000000000000")]
    [InlineData(AccountingEventKind.InvoicePaid, "billing:invoice:7:paid:638000000000000000")]
    [InlineData(AccountingEventKind.InvoiceVoided, "billing:invoice:7:voided:638000000000000000")]
    [InlineData(AccountingEventKind.PaymentRecorded, "billing:invoice:7:payment:91")]
    [InlineData(AccountingEventKind.PaymentReversed, "billing:invoice:7:reversal:91")]
    [InlineData(AccountingEventKind.Refunded, "billing:invoice:7:refund:91")]
    [InlineData(AccountingEventKind.CreditNoteIssued, "billing:creditnote:5:issued")]
    [InlineData(AccountingEventKind.CreditNoteVoided, "billing:creditnote:5:voided")]
    [InlineData(AccountingEventKind.CreditNoteApplied, "billing:creditnote:5:applied")]
    public void IdempotencyKey_IsBuiltFromIdsOnly(AccountingEventKind kind, string expected)
    {
        var record = New(kind, "ledger");
        var again = New(kind, "another-ledger");

        record.IdempotencyKey.Should().Be(expected);
        again.IdempotencyKey.Should().Be(expected, "the key names the change, not the plugin");
        record.IdempotencyKey.Length.Should().BeLessThanOrEqualTo(100);
        record.IdempotencyKey.Should().MatchRegex("^[A-Za-z0-9:._-]+$");
    }

    /// <summary>A factory refuses a kind that belongs to another factory.</summary>
    [Fact]
    public void Factories_RefuseAnotherFactorysKind()
    {
        var invoice = () => AccountingEventRecord.ForInvoice("ledger", 7, AccountingEventKind.Refunded, 1, Now);
        var entry = () => AccountingEventRecord.ForTransaction("ledger", 7, 91, AccountingEventKind.InvoicePaid, 1, Now);
        var note = () => AccountingEventRecord.ForCreditNote("ledger", 5, AccountingEventKind.InvoiceIssued, 1, Now);
        var blank = () => AccountingEventRecord.ForInvoice(" ", 7, AccountingEventKind.InvoiceIssued, 1, Now);

        invoice.Should().Throw<ArgumentException>();
        entry.Should().Throw<ArgumentException>();
        note.Should().Throw<ArgumentException>();
        blank.Should().Throw<ArgumentException>();
    }

    /// <summary>A new record is pending and due at once, and names exactly one document.</summary>
    [Fact]
    public void New_IsPendingAndDue()
    {
        var record = AccountingEventRecord.ForCreditNote("ledger", 5, AccountingEventKind.CreditNoteIssued, 1, Now);

        record.Status.Should().Be(AccountingEventStatus.Pending);
        record.IsDue(Now).Should().BeTrue();
        record.IsCreditNoteEvent.Should().BeTrue();
        record.InvoiceId.Should().BeNull();
    }

    /// <summary>A failed attempt backs off and doubles; the last allowed one fails the record for good.</summary>
    [Fact]
    public void FailedAttempts_BackOffThenFail()
    {
        var record = New(AccountingEventKind.InvoiceIssued, "ledger");

        record.Claim(Now, Lease).Should().BeTrue();
        record.MarkFailed(BillingErrors.AccountingPluginFailed, Now);
        record.Status.Should().Be(AccountingEventStatus.Pending);
        record.NextAttemptAt.Should().Be(Now + AccountingEventRecord.InitialBackoff);

        for (var i = 1; i < AccountingEventRecord.MaxAttempts; i++)
        {
            var at = record.NextAttemptAt;
            record.Claim(at, Lease).Should().BeTrue();
            record.MarkFailed(BillingErrors.AccountingPluginFailed, at);
        }

        record.Status.Should().Be(AccountingEventStatus.Failed);
        record.LastErrorCode.Should().Be(BillingErrors.AccountingPluginFailed);
        record.IsDue(DateTimeOffset.MaxValue).Should().BeFalse();
    }

    /// <summary>A claim that ran out without an answer is counted as an abandoned attempt, not claimed again at once.</summary>
    [Fact]
    public void ExpiredClaim_IsRecordedAsAbandoned()
    {
        var record = New(AccountingEventKind.InvoiceIssued, "ledger");
        record.Claim(Now, Lease).Should().BeTrue();

        record.Claim(Now + Lease, Lease).Should().BeFalse();

        record.Status.Should().Be(AccountingEventStatus.Pending);
        record.LastErrorCode.Should().Be(BillingErrors.AccountingAttemptAbandoned);
    }

    /// <summary>A delivered record is done and clears the last error.</summary>
    [Fact]
    public void MarkDone_ClearsTheError()
    {
        var record = New(AccountingEventKind.InvoiceIssued, "ledger");
        record.Claim(Now, Lease).Should().BeTrue();
        record.MarkFailed(BillingErrors.AccountingPluginTimedOut, Now);
        var at = record.NextAttemptAt;
        record.Claim(at, Lease).Should().BeTrue();

        record.MarkDone(at);

        record.Status.Should().Be(AccountingEventStatus.Done);
        record.LastErrorCode.Should().BeNull();
        record.CompletedAt.Should().Be(at);
    }

    /// <summary>A record that failed for good can be retried: it is pending and due at once with a fresh set of attempts.</summary>
    [Fact]
    public void Retry_GivesAFailedRecordFreshAttempts()
    {
        var record = FailedRecord();
        var later = Now.AddDays(1);

        record.Retry(later);

        record.Status.Should().Be(AccountingEventStatus.Pending);
        record.Attempts.Should().Be(0);
        record.IsDue(later).Should().BeTrue();
        record.LastErrorCode.Should().Be(BillingErrors.AccountingPluginFailed, "the error stays until the next attempt ends");
    }

    /// <summary>Only a failed record can be retried.</summary>
    [Fact]
    public void Retry_RefusesARecordThatHasNotFailed()
    {
        var record = New(AccountingEventKind.InvoiceIssued, "ledger");

        record.Invoking(r => r.Retry(Now)).Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// A record kept for a deleted document holds its ids and snapshot, so its key is unchanged once the foreign keys are
    /// set null, and the snapshot is dropped once it is delivered.
    /// </summary>
    [Fact]
    public void KeepForDeletedDocument_KeepsIdsAndSnapshotUntilDelivered()
    {
        var record = New(AccountingEventKind.PaymentRecorded, "ledger");
        var key = record.IdempotencyKey;

        record.KeepForDeletedDocument("{\"documentId\":7}");

        record.IsDocumentDeleted.Should().BeTrue();
        record.DeletedInvoiceId.Should().Be(7);
        record.DeletedInvoiceTransactionId.Should().Be(91);
        record.SubjectInvoiceId.Should().Be(7);
        record.IdempotencyKey.Should().Be(key);
        record.DocumentSnapshot.Should().NotBeNull();

        record.Claim(Now, Lease).Should().BeTrue();
        record.MarkDone(Now);
        record.DocumentSnapshot.Should().BeNull("the snapshot holds the billing identity and is no longer needed");
    }

    /// <summary>A record not yet delivered cannot be kept without a snapshot, and a record is kept only once.</summary>
    [Fact]
    public void KeepForDeletedDocument_RequiresASnapshotAndRunsOnce()
    {
        var record = New(AccountingEventKind.InvoiceVoided, "ledger");

        record.Invoking(r => r.KeepForDeletedDocument(null)).Should().Throw<ArgumentException>();

        record.KeepForDeletedDocument("{}");
        record.Invoking(r => r.KeepForDeletedDocument("{}")).Should().Throw<InvalidOperationException>();
    }

    /// <summary>A delivered record is kept by its ids alone, with no snapshot.</summary>
    [Fact]
    public void KeepForDeletedDocument_KeepsNoSnapshotForADeliveredRecord()
    {
        var record = New(AccountingEventKind.CreditNoteIssued, "ledger");
        record.Claim(Now, Lease).Should().BeTrue();
        record.MarkDone(Now);

        record.KeepForDeletedDocument(null);

        record.DeletedCreditNoteId.Should().Be(5);
        record.IsCreditNoteEvent.Should().BeTrue();
        record.DocumentSnapshot.Should().BeNull();
    }

    /// <summary>Builds a record that used every attempt and failed for good.</summary>
    /// <returns>The failed record.</returns>
    private static AccountingEventRecord FailedRecord()
    {
        var record = New(AccountingEventKind.InvoiceIssued, "ledger");
        var at = Now;
        for (var i = 0; i < AccountingEventRecord.MaxAttempts; i++)
        {
            record.Claim(at, Lease).Should().BeTrue();
            record.MarkFailed(BillingErrors.AccountingPluginFailed, at);
            at = record.NextAttemptAt;
        }

        record.Status.Should().Be(AccountingEventStatus.Failed);
        return record;
    }

    /// <summary>Builds a record of a kind for invoice 7, transaction 91 or credit note 5, at a fixed version.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="pluginId">The plugin.</param>
    /// <returns>The record.</returns>
    private static AccountingEventRecord New(AccountingEventKind kind, string pluginId)
    {
        const long version = 638000000000000000;
        return kind switch
        {
            AccountingEventKind.PaymentRecorded or AccountingEventKind.PaymentReversed or AccountingEventKind.Refunded =>
                AccountingEventRecord.ForTransaction(pluginId, 7, 91, kind, version, Now),
            AccountingEventKind.CreditNoteIssued or AccountingEventKind.CreditNoteVoided or AccountingEventKind.CreditNoteApplied =>
                AccountingEventRecord.ForCreditNote(pluginId, 5, kind, version, Now),
            _ => AccountingEventRecord.ForInvoice(pluginId, 7, kind, version, Now),
        };
    }
}
