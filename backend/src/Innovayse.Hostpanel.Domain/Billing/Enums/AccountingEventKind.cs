namespace Innovayse.Hostpanel.Domain.Billing.Enums;

/// <summary>
/// What happened to a billing document that an accounting plugin is told about (<see cref="AccountingEventRecord"/>).
/// Stored by name, so the names are never renamed. The first seven are about an invoice, the rest about a credit note.
/// </summary>
public enum AccountingEventKind
{
    /// <summary>An invoice left draft (or was raised already issued) and asks the client for payment.</summary>
    InvoiceIssued = 0,

    /// <summary>An issued invoice changed: its lines, dates, tax or applied credit.</summary>
    InvoiceUpdated = 1,

    /// <summary>An invoice became paid in full.</summary>
    InvoicePaid = 2,

    /// <summary>An issued invoice was cancelled.</summary>
    InvoiceVoided = 3,

    /// <summary>A payment was recorded against an invoice; the record names the transaction.</summary>
    PaymentRecorded = 4,

    /// <summary>A recorded payment was taken back by the gateway; the record names the reversal transaction.</summary>
    PaymentReversed = 5,

    /// <summary>Money was refunded on an invoice; the record names the refund transaction.</summary>
    Refunded = 6,

    /// <summary>A credit note was issued.</summary>
    CreditNoteIssued = 7,

    /// <summary>An issued credit note was voided.</summary>
    CreditNoteVoided = 8,

    /// <summary>An issued credit note was applied in full (to the client's credit balance or an invoice).</summary>
    CreditNoteApplied = 9,
}
