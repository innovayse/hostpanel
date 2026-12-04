/**
 * One accounting delivery the accounting plugin could not complete, the kinds of billing event it carries and the error
 * codes it ends with.
 */

/** Billing events delivered to an accounting plugin; the values are the names the API sends. */
export enum AccountingEventKind {
  InvoiceIssued = 'InvoiceIssued',
  InvoiceUpdated = 'InvoiceUpdated',
  InvoicePaid = 'InvoicePaid',
  InvoiceVoided = 'InvoiceVoided',
  PaymentRecorded = 'PaymentRecorded',
  PaymentReversed = 'PaymentReversed',
  Refunded = 'Refunded',
  CreditNoteIssued = 'CreditNoteIssued',
  CreditNoteVoided = 'CreditNoteVoided',
  CreditNoteApplied = 'CreditNoteApplied',
}

/** Error codes a failed delivery ends with; the values are the codes the API sends. */
export enum AccountingEventErrorCode {
  PluginFailed = 'ACCOUNTING_PLUGIN_FAILED',
  PluginTimedOut = 'ACCOUNTING_PLUGIN_TIMED_OUT',
  AttemptAbandoned = 'ACCOUNTING_ATTEMPT_ABANDONED',
  DocumentUnavailable = 'ACCOUNTING_DOCUMENT_UNAVAILABLE',
}

/** A delivery to the accounting plugin that failed and waits for staff to retry it. */
export interface FailedAccountingEvent {
  /** Unique event id. */
  id: number
  /** The accounting plugin the event is delivered to. */
  pluginId: string
  /** The billing event being delivered. */
  kind: AccountingEventKind
  /** The invoice the event is about, when it has one. */
  invoiceId: number | null
  /** The credit note the event is about, when it has one. */
  creditNoteId: number | null
  /** The payment transaction the event is about, when it has one. */
  transactionId: number | null
  /** True when the document the event is about no longer exists. */
  documentDeleted: boolean
  /** How many times the delivery was tried. */
  attempts: number
  /** Code of the last failure, null when none was recorded. */
  lastErrorCode: AccountingEventErrorCode | null
  /** ISO 8601 time the event was raised. */
  createdAt: string
}
