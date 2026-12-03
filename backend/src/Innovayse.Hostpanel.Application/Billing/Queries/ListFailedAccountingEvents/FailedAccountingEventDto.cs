namespace Innovayse.Hostpanel.Application.Billing.Queries.ListFailedAccountingEvents;

/// <summary>One accounting event delivery that failed for good. Ids and codes only; no document content.</summary>
/// <param name="Id">The record id, which the retry action takes.</param>
/// <param name="PluginId">The accounting plugin it was meant for.</param>
/// <param name="Kind">What happened to the document, by name.</param>
/// <param name="InvoiceId">The invoice it is about, existing or deleted; <see langword="null"/> for a credit note event.</param>
/// <param name="CreditNoteId">The credit note it is about, existing or deleted; <see langword="null"/> for an invoice event.</param>
/// <param name="TransactionId">The payment, reversal or refund it names, or <see langword="null"/>.</param>
/// <param name="DocumentDeleted">Whether the document was deleted since; the event is then delivered from its kept snapshot.</param>
/// <param name="Attempts">How many attempts were made.</param>
/// <param name="LastErrorCode">The <c>ACCOUNTING_*</c> code of the last failed attempt.</param>
/// <param name="CreatedAt">When the change happened (UTC).</param>
public sealed record FailedAccountingEventDto(
    int Id,
    string PluginId,
    string Kind,
    int? InvoiceId,
    int? CreditNoteId,
    int? TransactionId,
    bool DocumentDeleted,
    int Attempts,
    string? LastErrorCode,
    DateTimeOffset CreatedAt);
