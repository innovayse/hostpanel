/**
 * An invoice, its lines, its payments and the status rollup the lists show.
 * 
 * Kept together because none of them is meaningful alone: a line belongs to an invoice, a
 * transaction settles one, and the count is what a screen renders above a list of them.
 */

import type { CurrencyAmount } from '@/types/currency'

/** Single line item on an invoice. */
export interface InvoiceItem {
  /** Unique line item identifier. */
  id: number
  /** Human-readable charge description. */
  description: string
  /** Price per unit. */
  unitPrice: number
  /** Number of units. */
  quantity: number
  /** Line total (unitPrice x quantity). */
  amount: number
  /** Tax rate in percent the line was taxed at; 0 when the invoice carries no tax. */
  taxRate: number
  /** Tax on the line, in the invoice currency; the lines' tax adds up to the invoice's tax. */
  taxAmount: number
  /** SKU of the product the line was sold from, from its product snapshot; `null` for a line without one (a domain, a manual line). */
  sku: string | null
}

/** Payment, refund, or credit transaction recorded against an invoice. */
export interface InvoiceTransaction {
  /** Unique transaction identifier. */
  id: number
  /** Transaction date (ISO 8601). */
  date: string
  /** Payment gateway used. */
  gateway: string
  /** Gateway transaction reference. */
  transactionId: string
  /** Transaction amount. */
  amount: number
  /** Transaction fees charged by the gateway. */
  fees: number
  /** Transaction type: Payment, Refund, Credit or Reversal. */
  type: string
  /** Optional admin notes. */
  notes?: string
}

/** The dates of one invoice. */
export interface InvoiceDates {
  /** ISO 8601 invoice date. */
  invoiceDate: string
  /** ISO 8601 due date. */
  dueDate: string
  /** ISO 8601 creation timestamp. */
  createdAt: string
  /** ISO 8601 payment timestamp, null when never paid. */
  paidAt: string | null
}

/** The money figures of one invoice, in the invoice's own currency. */
export interface InvoiceAmounts {
  /** Sub-total before tax and credit. */
  subTotal: number
  /** Credit applied to the invoice. */
  credit: number
  /** Computed tax amount. */
  tax: number
  /** Tax rate percentage. */
  taxRate: number
  /** Total amount due. */
  total: number
}

/** How one invoice is, or is to be, paid. */
export interface InvoicePayment {
  /** Payment method to show (bank transfer while one is awaited), null when none is set. */
  method: string | null
  /** The method stored on the invoice, null when none is; an editing form starts from this one. */
  recordedMethod: string | null
  /** Gateway transaction reference, null while unpaid. */
  gatewayTransactionId: string | null
}

/** One invoice as the detail screen reads it (`GET /api/billing/{id}`). */
export interface InvoiceDetail {
  /** Unique invoice identifier. */
  id: number
  /** Associated client identifier. */
  clientId: number
  /** Display name of the owning client; every invoice has one, since its client cannot be deleted. */
  clientName: string
  /** Invoice status (Draft, Unpaid, Paid, Overdue, Cancelled, Refunded, Collections, PaymentPending, PartiallyRefunded). */
  status: string
  /** ISO 4217 code of the currency the invoice is issued in. */
  currency: string
  /** Invoice, due, creation and payment dates. */
  dates: InvoiceDates
  /** Sub-total, credit, tax, tax rate and total. */
  amounts: InvoiceAmounts
  /** What is still owed, as the API computes it: the total less the payments recorded; 0 for Paid, PartiallyRefunded, Refunded or Cancelled. */
  amountDue: number
  /** What a refund may still take: the amount paid less every refund and credit note, less what pending gateway refunds hold; 0 unless the invoice is paid. */
  refundableAmount: number
  /** What a credit note may still cover: the charge before credit less every refund and every account credit note; 0 unless the invoice is paid, and 0 for a credit top-up. */
  creditableAmount: number
  /** Whether this is a credit top-up invoice: one fixed line that puts its amount on the client's balance when paid. */
  isCreditTopUp: boolean
  /** Whether the invoice was raised under the reverse charge: no tax is added and the client accounts for it. */
  reverseCharge: boolean
  /** The client's VAT number the reverse charge was applied for, null when it does not apply. */
  clientVatNumber: string | null
  /** Payment method and gateway reference. */
  payment: InvoicePayment
  /** Optional admin notes. */
  notes: string | null
  /** Line items on the invoice. */
  items: InvoiceItem[]
  /** Payment/refund/credit transactions. */
  transactions: InvoiceTransaction[]
  /** Gateway refunds the payment plugin accepted but had not paid out when they were started, oldest first; the ones still Pending hold their amount. */
  pendingRefunds: PendingGatewayRefund[]
  /** True when a line charges for a plugin's offer; such an invoice takes no account credit note. */
  hasOfferLines: boolean
}

/** Where a gateway refund the payment plugin accepted stands, exactly as the API sends it. */
export enum PendingGatewayRefundStatus {
  /** Waiting for the gateway to pay out; its amount is held. */
  Pending = 'Pending',
  /** Paid out and recorded on the invoice. */
  Completed = 'Completed',
  /** Ended without a payout; its amount is released. */
  Failed = 'Failed',
  /** Paid out, but the invoice refused to record it; staff resolve it by hand and its amount stays held. */
  NeedsAttention = 'NeedsAttention',
}

/** One gateway refund that is not paid out yet, or ended (`pendingRefunds` of the invoice detail). */
export interface PendingGatewayRefund {
  /** Unique pending refund identifier. */
  id: number
  /** Amount refunded, in the invoice currency. */
  amount: number
  /** ISO 4217 code of the invoice currency. */
  currency: string
  /** Where the refund stands. */
  status: PendingGatewayRefundStatus
  /** When the refund was started (ISO 8601). */
  createdAt: string
  /** When the plugin was last asked about it (ISO 8601), null if never. */
  checkedAt: string | null
  /** When it reached a final status (ISO 8601), null while pending. */
  resolvedAt: string | null
  /** Link the payee opens to receive the refund, null when there is none; shown only when it is https. */
  claimUrl: string | null
  /** Why the refund needs staff attention (plain text), null for any other status or when none was recorded. */
  attentionReason: string | null
}

/** One row of an invoice list (`GET /api/billing`). */
export interface Invoice {
  /** Unique invoice identifier. */
  id: number
  /** Associated client identifier. */
  clientId: number
  /** Display name of the owning client; every invoice has one, since its client cannot be deleted. */
  clientName: string
  /** Invoice status (Draft, Unpaid, Paid, Overdue, Cancelled, Refunded, Collections, PaymentPending, PartiallyRefunded). */
  status: string
  /** ISO 8601 due date. */
  dueDate: string
  /** ISO 8601 creation timestamp. */
  createdAt: string
  /** ISO 8601 invoice date. */
  invoiceDate: string
  /** ISO 8601 payment timestamp, if paid. */
  paidAt?: string
  /** Total amount due. */
  total: number
  /** Sub-total before tax and credit. */
  subTotal: number
  /** Computed tax amount. */
  tax: number
  /** Payment method label. */
  paymentMethod?: string
  /** ISO 4217 code of the currency the invoice is issued in; absent on an answer that does not carry it. */
  currency?: string
}

/** Invoice count and total for a single status. */
export interface InvoiceStatusCount {
  /** Number of invoices in this status. */
  count: number
  /** Sum of totals for invoices in this status, one entry per currency; empty when there are none. */
  totals: CurrencyAmount[]
}

/** The invoice filters both invoice lists share (the staff list and the tab of a client): status and creation period. */
export interface InvoiceListFilters {
  /** Keep only the invoices in this lifecycle status; undefined for every status. */
  status?: InvoiceStatus
  /** First creation day to keep (ISO 8601 date); undefined for no lower bound. */
  from?: string
  /** Last creation day to keep (ISO 8601 date), the whole day included; undefined for no upper bound. */
  to?: string
}

/** What narrows an invoice list: the search text and the shared filters; each member left out means no narrowing. */
export interface InvoiceFilters extends InvoiceListFilters {
  /** Search term matched against the invoice id and the payment method; empty for none. */
  search?: string
  /** Keep only the invoices of this client; the staff list only, the tab of a client names its client in the address. */
  clientId?: number
}

/** One line of a new invoice. */
export interface InvoiceItemInput {
  /** Human-readable charge description. */
  description: string
  /** Price per unit. */
  unitPrice: number
  /** Number of units. */
  quantity: number
}

/** Body of `POST /billing`. */
export interface CreateInvoicePayload {
  /** The client to invoice. */
  clientId: number
  /** ISO 8601 due date. */
  dueDate: string
  /** Line items to include. */
  items: InvoiceItemInput[]
  /** True to create as draft, false to create unpaid. */
  isDraft: boolean
}

/**
 * One entry of `PUT /billing/{id}/items`, mirroring the API UpdateItemEntryRequest:
 * `id` is null for a new line, and `isDeleted` removes an existing one.
 */
export interface InvoiceItemUpdate extends InvoiceItemInput {
  /** Existing line item id; null for a new line. */
  id: number | null
  /** When true, the line is removed from the invoice. */
  isDeleted: boolean
}

/** Body of `PUT /billing/{id}/options`. */
export interface InvoiceOptionsPayload {
  /** ISO 8601 invoice date. */
  invoiceDate: string
  /** ISO 8601 due date. */
  dueDate: string
  /** Payment method label; null when the invoice has none. */
  paymentMethod: string | null
  /** Tax rate percentage. */
  taxRate: number
}

/** Body of `POST /billing/{id}/payment`. */
export interface InvoicePaymentPayload {
  /** ISO 8601 payment date. */
  date: string
  /** Payment gateway used. */
  gateway: string
  /** Gateway transaction reference. */
  transactionId: string
  /** Amount paid. */
  amount: number
  /** Gateway fees, when any. */
  fees?: number
  /** Admin notes, when any. */
  notes?: string
}

/** Body of `POST /billing/{id}/refund`. */
export interface InvoiceRefundPayload {
  /** Amount to refund; greater than 0 and at most what is still refundable. */
  amount: number
  /** Kind of refund. */
  refundType: InvoiceRefundType
  /** Payment method recorded for a Manual refund; left off for the other kinds. */
  gateway?: string
  /** External reference of a Manual refund. */
  refundTransactionId?: string
  /** Admin notes, when any. */
  notes?: string
}

/** Identifier the API answers a create or duplicate with. */
export interface CreatedId {
  /** The new record id. */
  id: number
}

/** Status of an invoice, exactly as the API sends it. */
export enum InvoiceStatus {
  Draft = 'Draft',
  Unpaid = 'Unpaid',
  Paid = 'Paid',
  Overdue = 'Overdue',
  Cancelled = 'Cancelled',
  Refunded = 'Refunded',
  Collections = 'Collections',
  PaymentPending = 'PaymentPending',
  /** Paid, and part of the money refunded; the rest can still be refunded. */
  PartiallyRefunded = 'PartiallyRefunded',
}

/** Kinds of transaction recorded against an invoice. */
export enum InvoiceTransactionType {
  Payment = 'Payment',
  Refund = 'Refund',
  Credit = 'Credit',
  /** A payment the gateway took back after it was recorded (failed after confirmation or charged back); the invoice owes it again. */
  Reversal = 'Reversal',
}

/** Refund kinds the API understands. */
export enum InvoiceRefundType {
  Gateway = 'Gateway',
  Manual = 'Manual',
  CreditBalance = 'CreditBalance',
}

/** Actions `POST /billing/bulk` applies to several invoices at once. */
export enum InvoiceBulkAction {
  MarkPaid = 'MarkPaid',
  MarkUnpaid = 'MarkUnpaid',
  MarkCancelled = 'MarkCancelled',
  Duplicate = 'Duplicate',
  Delete = 'Delete',
}

/** Closed set of ways an invoice detail screen is opened (the route action). */
export const InvoiceOpenAction = {
  /** Read-only view. */
  View: 'view',
  /** Editable. */
  Edit: 'edit',
} as const

/** One of the {@link InvoiceOpenAction} values. */
export type InvoiceOpenAction = (typeof InvoiceOpenAction)[keyof typeof InvoiceOpenAction]

/** Tabs of the invoice detail screen. */
export enum InvoiceTab {
  Summary = 'summary',
  Payment = 'payment',
  Options = 'options',
  Credit = 'credit',
  Refund = 'refund',
  Notes = 'notes',
  Fulfilment = 'fulfilment',
  /** The credit notes of the invoice. */
  CreditNotes = 'creditNotes',
}

/** What a fulfilment record does for the invoice. */
export enum FulfilmentKind {
  /** Provision the purchase after the invoice was paid. */
  Paid = 'Paid',
  /** Undo the purchase after a refund. */
  Refunded = 'Refunded',
  /** Lapse the purchase after the invoice stopped being paid. */
  Lapsed = 'Lapsed',
}

/** Where a fulfilment record is in its run. */
export enum FulfilmentStatus {
  /** Waiting for its turn. */
  Pending = 'Pending',
  /** The plugin is working on it. */
  Processing = 'Processing',
  /** Finished successfully. */
  Done = 'Done',
  /** Gave up after an error; final until staff retry it. */
  Failed = 'Failed',
}

/** One run of a fulfilment plugin for an invoice, as `GET /billing/{id}/fulfilment` lists it. */
export interface FulfilmentRecord {
  /** Record id. */
  id: number
  /** Invoice the record belongs to. */
  invoiceId: number
  /** Plugin that does the work. */
  pluginId: string
  /** What the record does. */
  kind: FulfilmentKind
  /** Where the record is in its run. */
  status: FulfilmentStatus
  /** How many times the plugin was tried. */
  attempts: number
  /** When the next attempt is due (ISO 8601); the API always sends it. */
  nextAttemptAt: string
  /** Sentence for the last failed attempt in the caller's language, for staff; null when it did not fail. */
  lastErrorMessage: string | null
  /** When the record finished (ISO 8601); null while it has not. */
  completedAt: string | null
  /** When the record was created (ISO 8601). */
  createdAt: string
  /** True when the API accepts a manual retry of the record. */
  canRetry: boolean
  /** Why a pending record is not being delivered, in the caller's language; null while nothing holds it back. */
  waitingReason: string | null
}
