/**
 * Pinia store for admin invoices.
 *
 * Owns the global invoice list, the client-scoped list, the open invoice and every invoice
 * mutation. It is the only caller of `useInvoicesApi`; a refusal becomes the API sentence in
 * `error` (and the per-field messages in `fieldErrors`), so no view holds a `catch`.
 */

import { defineStore } from 'pinia'
import { ref } from 'vue'
import { useInvoicesApi } from '@/composables/apis/useInvoicesApi'
import { runAction } from '@/lib/runAction'
import type { DownloadedFile } from '@/types/download'
import type {
  CreateInvoicePayload,
  FulfilmentRecord,
  Invoice,
  InvoiceDetail,
  InvoiceFilters,
  InvoiceItemInput,
  InvoiceItemUpdate,
  InvoiceOptionsPayload,
  InvoicePaymentPayload,
  InvoiceRefundPayload,
} from '@/types/invoice'
import { LEDGER_PAGE_SIZE, LOOKUP_PAGE_SIZE } from '@/lib/limits'

/** Loads, creates and changes invoices for the admin billing screens. */
export const useBillingStore = defineStore('billing', () => {
  const api = useInvoicesApi()

  /** Loaded invoices list (global). */
  const invoices = ref<Invoice[]>([])

  /** Total number of invoices across all pages (global). */
  const totalCount = ref(0)

  /** True while a request is in flight. */
  const loading = ref(false)

  /** Sentence for the last failed request, null when none. */
  const error = ref<string | null>(null)

  /** Per-field messages of the last refused request, keyed by camelCase field name. */
  const fieldErrors = ref<Record<string, string>>({})

  /** Currently loaded invoice detail. */
  const currentInvoice = ref<InvoiceDetail | null>(null)

  /** Client-scoped invoices list. */
  const clientInvoices = ref<Invoice[]>([])

  /** Total number of client-scoped invoices. */
  const clientInvoicesTotal = ref(0)

  /** Fulfilment records of the open invoice, oldest first. */
  const fulfilment = ref<FulfilmentRecord[]>([])

  /** True while the fulfilment records are loading; separate from `loading` so the page does not flicker. */
  const fulfilmentLoading = ref(false)

  /** Sentence for the last failed fulfilment load, null when none; separate from `error` so the tab reports its own failure. */
  const fulfilmentError = ref<string | null>(null)

  /** Sentence for the last refused fulfilment retry, null when none; separate from `error` so a refusal never reaches the invoice page. */
  const fulfilmentRetryError = ref<string | null>(null)

  /** Counts fulfilment loads, so the answer of an earlier load never overwrites a later one. */
  let fulfilmentLoadCount = 0

  /** The invoice the latest fulfilment load asked for, i.e. the invoice staff have open; null before any load. */
  let fulfilmentInvoiceId: number | null = null

  /**
   * Runs one request with the loading flag and the error state around it.
   *
   * @param task - The request to run.
   * @returns The outcome: the value on success, a failure whose sentence is in `error`.
   */
  const run = async <T>(task: () => Promise<T>) => {
    loading.value = true
    const result = await runAction(error, task, fieldErrors)
    loading.value = false
    return result
  }

  /**
   * Runs a mutation of one invoice and reloads that invoice so the screen shows the result.
   *
   * @param id - The invoice id.
   * @param mutation - The request that changes the invoice.
   * @returns True when the change was accepted; false when refused (see `error`).
   */
  const mutateInvoice = async (id: number, mutation: () => Promise<unknown>): Promise<boolean> => {
    const result = await run(async () => {
      await mutation()
      currentInvoice.value = await api.get(id)
    })
    return result.ok
  }

  /**
   * Fetches a page of all invoices, narrowed by the server.
   *
   * @param page - Page number (1-based).
   * @param filters - The search text and the client, status and period filters; a member left out does not narrow.
   * @param pageSize - Items per page.
   * @returns Promise that resolves when data is loaded.
   */
  const fetchAll = async (page = 1, filters: InvoiceFilters = {}, pageSize = LEDGER_PAGE_SIZE): Promise<void> => {
    const result = await run(() => api.list(page, pageSize, filters))
    if (result.ok) {
      invoices.value = result.value.items
      totalCount.value = result.value.totalCount
    }
  }

  /**
   * Fetches a single invoice by id and sets `currentInvoice`.
   *
   * @param id - The invoice id to fetch.
   * @returns Promise that resolves when the invoice is loaded.
   */
  const fetchById = async (id: number): Promise<void> => {
    const result = await run(() => api.get(id))
    if (result.ok) {
      currentInvoice.value = result.value
    }
  }

  /**
   * Fetches a page of the invoices of one client, narrowed by the server.
   *
   * @param clientId - The client id.
   * @param page - Page number (1-based).
   * @param filters - The search text and the status and period filters; a member left out does not narrow.
   * @param pageSize - Items per page.
   * @returns Promise that resolves when data is loaded.
   */
  const fetchClientInvoices = async (
    clientId: number | string,
    page = 1,
    filters: InvoiceFilters = {},
    pageSize = LEDGER_PAGE_SIZE,
  ): Promise<void> => {
    const result = await run(() => api.listByClient(clientId, page, pageSize, filters))
    if (result.ok) {
      clientInvoices.value = result.value.items
      clientInvoicesTotal.value = result.value.totalCount
    }
  }

  /**
   * Loads the latest invoices of a client for a picker. It touches neither the lists the screens
   * show nor the store error: a failed lookup is not surfaced, the picker is just empty.
   *
   * @param clientId - The client id.
   * @returns Up to one lookup page of the client's invoices; empty when the call failed.
   */
  const fetchClientInvoiceOptions = async (clientId: number | string): Promise<Invoice[]> => {
    /** Throwaway error ref: a failed picker lookup is deliberately silent. */
    const quiet = ref<string | null>(null)
    const result = await runAction(quiet, () => api.listByClient(clientId, 1, LOOKUP_PAGE_SIZE))
    return result.ok ? result.value.items : []
  }

  /**
   * Creates a new invoice for a client.
   *
   * @param clientId - The client to invoice.
   * @param dueDate - ISO 8601 due date string.
   * @param items - Line items to include.
   * @param isDraft - Whether to create as draft (true) or unpaid (false).
   * @returns The new invoice id, or null when refused (see `error`).
   */
  const createInvoice = async (
    clientId: number,
    dueDate: string,
    items: InvoiceItemInput[],
    isDraft: boolean,
  ): Promise<number | null> => {
    const payload: CreateInvoicePayload = { clientId, dueDate, items, isDraft }
    const result = await run(() => api.create(payload))
    return result.ok ? result.value.id : null
  }

  /**
   * Replaces the line items of an invoice, then reloads it.
   *
   * @param invoiceId - The invoice to update.
   * @param items - The item changes to apply.
   * @returns True when saved; false when refused (see `error`).
   */
  const updateItems = (invoiceId: number, items: InvoiceItemUpdate[]): Promise<boolean> =>
    mutateInvoice(invoiceId, () => api.updateItems(invoiceId, items))

  /**
   * Updates invoice options (dates, payment method, tax rate), then reloads it.
   *
   * @param invoiceId - The invoice to update.
   * @param options - The new options.
   * @returns True when saved; false when refused (see `error`).
   */
  const updateOptions = (invoiceId: number, options: InvoiceOptionsPayload): Promise<boolean> =>
    mutateInvoice(invoiceId, () => api.updateOptions(invoiceId, options))

  /**
   * Updates the admin notes of an invoice, then reloads it.
   *
   * @param invoiceId - The invoice to update.
   * @param notes - Notes text.
   * @returns True when saved; false when refused (see `error`).
   */
  const updateNotes = (invoiceId: number, notes: string): Promise<boolean> =>
    mutateInvoice(invoiceId, () => api.updateNotes(invoiceId, notes))

  /**
   * Publishes a draft invoice (Draft to Unpaid), then reloads it.
   *
   * @param id - The invoice id to publish.
   * @returns True when published; false when refused (see `error`).
   */
  const publishInvoice = (id: number): Promise<boolean> => mutateInvoice(id, () => api.publish(id))

  /**
   * Cancels an invoice, then reloads it.
   *
   * @param id - The invoice id.
   * @returns True when cancelled; false when refused (see `error`).
   */
  const cancelInvoice = (id: number): Promise<boolean> => mutateInvoice(id, () => api.cancel(id))

  /**
   * Records a payment against an invoice, then reloads it.
   *
   * @param id - The invoice id.
   * @param payment - Payment details.
   * @returns True when recorded; false when refused (see `error`).
   */
  const addPayment = (id: number, payment: InvoicePaymentPayload): Promise<boolean> =>
    mutateInvoice(id, () => api.addPayment(id, payment))

  /**
   * Records a payment against an invoice without reloading it, for screens that do not show the
   * invoice (the Offline CC form). The invoice screen uses {@link addPayment}, which reloads.
   *
   * @param id - The invoice id.
   * @param payment - Payment details.
   * @returns True when recorded; false when refused (see `error` and `fieldErrors`).
   */
  const recordPayment = async (id: number, payment: InvoicePaymentPayload): Promise<boolean> => {
    const result = await run(() => api.addPayment(id, payment))
    return result.ok
  }

  /**
   * Applies a credit amount to an invoice, then reloads it.
   *
   * @param id - The invoice id.
   * @param amount - Credit amount to apply.
   * @returns True when applied; false when refused (see `error`).
   */
  const applyCredit = (id: number, amount: number): Promise<boolean> =>
    mutateInvoice(id, () => api.applyCredit(id, amount))

  /**
   * Removes a credit amount from an invoice, then reloads it.
   *
   * @param id - The invoice id.
   * @param amount - The credit amount to remove.
   * @returns True when removed; false when refused (see `error`).
   */
  const removeCredit = (id: number, amount: number): Promise<boolean> =>
    mutateInvoice(id, () => api.removeCredit(id, amount))

  /**
   * Refunds a payment transaction, then reloads the invoice.
   *
   * @param id - The invoice id.
   * @param refund - Refund details.
   * @returns True when refunded; false when refused (see `error`).
   */
  const refundPayment = (id: number, refund: InvoiceRefundPayload): Promise<boolean> =>
    mutateInvoice(id, () => api.refund(id, refund))

  /**
   * Asks the payment plugin now where a pending gateway refund stands, then reloads the invoice so the row, the
   * refundable amount and, when the refund was paid out, the transactions show the result.
   *
   * @param id - The invoice id.
   * @param refundId - The pending refund id.
   * @returns True when checked; false when refused (see `error`).
   */
  const checkPendingRefund = (id: number, refundId: number): Promise<boolean> =>
    mutateInvoice(id, () => api.checkPendingRefund(id, refundId))

  /**
   * Duplicates an existing invoice.
   *
   * @param id - The invoice id to duplicate.
   * @returns The new invoice id, or null when refused (see `error`).
   */
  const duplicateInvoice = async (id: number): Promise<number | null> => {
    const result = await run(() => api.duplicate(id))
    return result.ok ? result.value.id : null
  }

  /**
   * Deletes an invoice.
   *
   * @param id - The invoice id to delete.
   * @returns True when deleted; false when refused (see `error`).
   */
  const deleteInvoice = async (id: number): Promise<boolean> => {
    const result = await run(() => api.remove(id))
    return result.ok
  }

  /**
   * Applies one action to several invoices.
   *
   * @param ids - Invoice ids.
   * @param action - Bulk action name (e.g. `MarkPaid`, `MarkUnpaid`, `MarkCancelled`, `Duplicate`, `Delete`).
   * @returns True when applied; false when refused (see `error`).
   */
  const bulkAction = async (ids: number[], action: string): Promise<boolean> => {
    return (await run(() => api.bulk(ids, action))).ok
  }

  /**
   * Downloads an invoice's PDF as a file.
   *
   * @param id - Invoice id.
   * @returns The PDF and its name, or null when refused (see `error`).
   */
  const downloadPdf = async (id: number): Promise<DownloadedFile | null> => {
    const result = await run(() => api.pdf(id))
    return result.ok ? result.value : null
  }

  /**
   * Loads the fulfilment records of an invoice into `fulfilment`. A failure lands in
   * `fulfilmentError`, never in the page-level `error`.
   *
   * @param id - The invoice id.
   * @returns Resolves when the request has settled.
   */
  const fetchFulfilment = async (id: number): Promise<void> => {
    fulfilmentLoadCount += 1
    fulfilmentInvoiceId = id
    /** Number of this load; a later load makes it stale. */
    const loadId = fulfilmentLoadCount
    fulfilmentLoading.value = true
    // The previous invoice's failure must not show above this invoice's records.
    fulfilmentError.value = null
    // A refused retry of the previous invoice must not show on this one either.
    fulfilmentRetryError.value = null
    /** Sentence of this load's refusal, kept apart from the page-level `error`; null when it succeeds. */
    const failure = ref<string | null>(null)
    const result = await runAction(failure, () => api.listFulfilment(id))
    if (loadId !== fulfilmentLoadCount) {
      return
    }
    fulfilmentLoading.value = false
    fulfilmentError.value = failure.value
    if (result.ok) {
      fulfilment.value = result.value
    }
  }

  /**
   * Asks for another attempt of a fulfilment record, then reloads the list so the tab shows the
   * record as it now stands. The reload happens only while that invoice is still the open one, so
   * a slow retry never replaces (or makes stale) the records of the invoice opened since. A
   * refusal is written to `fulfilmentRetryError` under the same condition.
   *
   * @param invoiceId - The invoice id.
   * @param recordId - The fulfilment record id.
   * @returns True when the retry was accepted; false when refused (see `fulfilmentRetryError`,
   * never the page-level `error`).
   */
  const retryFulfilment = async (invoiceId: number, recordId: number): Promise<boolean> => {
    fulfilmentRetryError.value = null
    /** Sentence of this retry's refusal, held apart until its invoice is known to still be open. */
    const failure = ref<string | null>(null)
    const result = await runAction(failure, () => api.retryFulfilment(invoiceId, recordId))
    /** True while the retried invoice is still the one staff have open. */
    const stillOpen = fulfilmentInvoiceId === null || fulfilmentInvoiceId === invoiceId
    if (!result.ok && stillOpen) {
      fulfilmentRetryError.value = failure.value
    }
    if (result.ok && stillOpen) {
      await fetchFulfilment(invoiceId)
    }
    return result.ok
  }

  return {
    invoices,
    totalCount,
    loading,
    error,
    fieldErrors,
    currentInvoice,
    clientInvoices,
    clientInvoicesTotal,
    fulfilment,
    fulfilmentLoading,
    fulfilmentError,
    fulfilmentRetryError,
    fetchAll,
    fetchById,
    downloadPdf,
    fetchClientInvoices,
    fetchClientInvoiceOptions,
    createInvoice,
    updateItems,
    updateOptions,
    updateNotes,
    publishInvoice,
    cancelInvoice,
    addPayment,
    recordPayment,
    applyCredit,
    removeCredit,
    refundPayment,
    checkPendingRefund,
    duplicateInvoice,
    deleteInvoice,
    bulkAction,
    fetchFulfilment,
    retryFulfilment,
  }
})
