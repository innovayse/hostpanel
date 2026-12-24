/**
 * Pinia store for one invoice: reading it, starting its hosted-gateway payment from
 * `pages/invoices/[id]/pay.vue`, and verifying that payment on `pages/payment/result.vue`.
 *
 * Owns the loaded invoice, the payment gateways (and whether reading them failed), the in-flight
 * flag and the refusal sentence, so the pages render them and never wrap an API call in their
 * own try/catch. Invoices are paid only through a hosted gateway; there are no saved methods here.
 * URLs and transport belong to {@link useBillingApi}.
 *
 * @module stores/invoicepayment
 */

import { defineStore } from 'pinia'
import { useBillingApi } from '~/composables/apis/useBillingApi'
import { apiErrorMessage } from '~/lib/errorHandler'
import { usePortalSummaryStore } from '~/stores/portalSummary'
import { printBlob } from '~/utils/printBlob'
import { saveBlob } from '~/utils/saveBlob'
import type { BankTransferDetails } from '~/types/banktransferdetails'
import type { ClientInvoice } from '~/types/clientinvoice'
import type { GatewayMethod } from '~/types/gatewaymethod'
import type { GatewayStart } from '~/types/gatewaystart'
import { GatewayPaymentState } from '~/types/gatewaypaymentstate'
import { asGatewayFailureReason, type GatewayFailureReason } from '~/types/gatewayfailurereason'
import { InvoiceStatus } from '~/types/invoicestatus'
import { PaymentModule } from '~/types/paymentmodule'
import type { PaymentTarget } from '~/types/paymenttarget'
import type { PaymentReturnParameter } from '~/types/paymentreturnparameter'
import { isSafeGatewayStart } from '~/utils/externalRedirect'
import { isHostedGatewayModule } from '~/utils/paymentModules'
import { translate } from '~/utils/translate'

/**
 * Payment state for the invoice payment page.
 *
 * @returns The payment state and the actions that change it.
 */
export const useInvoicePaymentStore = defineStore('invoicePayment', () => {
  const billing = useBillingApi()

  /** The invoice on screen; null until {@link loadInvoice} or after a failed read. */
  const invoice = ref<ClientInvoice | null>(null)

  /** Whether the invoice is being read. */
  const invoiceLoading = ref(false)

  /** The sentence for the last failed invoice read; empty when there is none to show. */
  const invoiceError = ref('')

  /** The gateways an invoice can be paid through; empty until {@link loadPaymentOptions}. */
  const gatewayMethods = ref<GatewayMethod[]>([])

  /** The sentence for a failed gateway-list read; empty when the list was read (even if it is empty). */
  const optionsError = ref('')

  /**
   * The first plugin-backed gateway (not a fixed module id, so a second gateway plugin is not
   * silently ignored), or null when the bank transfer is all there is.
   */
  const hostedGatewayModule = computed<string | null>(() =>
    gatewayMethods.value
      .find(m => isHostedGatewayModule(m.module))?.module ?? null)

  /**
   * Whether the manual bank transfer is among the ways this invoice can be paid, which the admin switches on in the
   * integrations; the panel offers the choice only then.
   */
  const bankTransferOffered = computed<boolean>(() =>
    gatewayMethods.value.some(m => m.module === PaymentModule.BankTransfer))

  /** The bank details and the reference of the transfer waiting on the invoice; null while none waits or before it is read. */
  const bankTransfer = ref<BankTransferDetails | null>(null)

  /** The sentence for a failed bank details read; empty when there is none to show. */
  const bankTransferError = ref('')

  /**
   * Reads one invoice with its line items.
   *
   * @param id - Invoice id.
   * @returns The invoice; null when it could not be read ({@link invoiceError} holds the sentence).
   */
  const loadInvoice = async (id: string): Promise<ClientInvoice | null> => {
    invoiceLoading.value = true
    invoiceError.value = ''
    invoice.value = null
    bankTransfer.value = null
    bankTransferError.value = ''
    try {
      invoice.value = await billing.fetchInvoice(id)
    } catch (e: unknown) {
      invoiceError.value = apiErrorMessage(e)
    } finally {
      invoiceLoading.value = false
    }
    return invoice.value
  }

  /**
   * Reads the bank details of the transfer waiting on the loaded invoice. Nothing is asked unless the invoice says a bank
   * transfer waits on it, so an open, paid or imported pending invoice never shows bank details.
   *
   * @param id - Invoice id.
   * @returns Nothing; a refused read leaves its sentence in {@link bankTransferError}.
   */
  const loadBankTransfer = async (id: string): Promise<void> => {
    bankTransfer.value = null
    bankTransferError.value = ''
    if (!invoice.value?.isBankTransferPending) {
      return
    }
    try {
      bankTransfer.value = await billing.fetchBankTransfer(id)
    } catch (e: unknown) {
      bankTransferError.value = apiErrorMessage(e)
    }
  }

  /**
   * Reads what the payer can pay this invoice with: the available gateways, less those the product groups it charges do not
   * allow. A list that cannot be read is
   * kept apart from "no gateway": {@link optionsError} holds the sentence so the page can offer a retry.
   *
   * @param invoiceId - The invoice being paid.
   * @returns Nothing.
   */
  const loadPaymentOptions = async (invoiceId: string): Promise<void> => {
    optionsError.value = ''
    try {
      gatewayMethods.value = await billing.fetchGatewayMethods({ invoiceId })
    } catch (e: unknown) {
      gatewayMethods.value = []
      optionsError.value = apiErrorMessage(e)
    }
  }

  /** The number of the order the last verified payment was for; empty for an invoice or before an answer. */
  const verifiedOrderNumber = ref('')

  /** Why the last verified payment was not taken, when the backend knows; `undefined` otherwise. */
  const verifiedFailureReason = ref<GatewayFailureReason | undefined>(undefined)

  /**
   * Asks the backend to settle a hosted-gateway payment with the bank, and keeps the order's
   * number from the answer in {@link verifiedOrderNumber}.
   *
   * A failure is never read as a decline: the money may well have moved, so it is reported as
   * {@link GatewayPaymentState.Unknown} and the reconciler settles the record regardless.
   *
   * @param target - Whether the payment was raised against an order or an invoice.
   * @param id - The order or invoice id.
   * @param paymentToken - The order's payment token; ignored for an invoice.
   * @param returnParameters - What the gateway returned the payer with; the backend hands it to a plugin that completes a
   * payment from the return request before it reads the status.
   * @returns What the bank said, or `Unknown` when no answer could be had.
   */
  const verifyGatewayPayment = async (
    target: PaymentTarget,
    id: string,
    paymentToken?: string,
    returnParameters: PaymentReturnParameter[] = []
  ): Promise<GatewayPaymentState> => {
    try {
      const { state, orderNumber, failureReason } = await billing.completeGatewayPayment(target, id, paymentToken, returnParameters)
      verifiedOrderNumber.value = orderNumber ?? ''
      verifiedFailureReason.value = state === GatewayPaymentState.Paid ? undefined : asGatewayFailureReason(failureReason)
      if (state === GatewayPaymentState.Paid) {
        // The bell and the side menu count unpaid invoices; read them again in the background.
        void usePortalSummaryStore().refresh()
      }
      return state
    } catch {
      verifiedFailureReason.value = undefined
      return GatewayPaymentState.Unknown
    }
  }

  /** True while a payment request is in flight (and after a gateway hand-off, until the browser leaves). */
  const submitting = ref(false)

  /** The sentence to show for the last refused payment; empty when there is nothing to report. */
  const error = ref('')

  /**
   * Clears the state left by a previous invoice, called when the payment page opens.
   *
   * @returns Nothing.
   */
  const reset = (): void => {
    submitting.value = false
    error.value = ''
  }

  /**
   * Clears only the last error, called before a new attempt that never reaches the API.
   *
   * @returns Nothing.
   */
  const clearError = (): void => {
    error.value = ''
  }

  /**
   * Starts a hosted-gateway payment and returns where and how the browser must go next: a redirect, an auto
   * submitted form or a browser step.
   *
   * On success {@link submitting} stays true: the page navigates away, and re-enabling the
   * buttons for that moment would invite a second payment.
   *
   * @param invoiceId - Invoice to pay.
   * @param module - Gateway plugin module id.
   * @param returnUrl - Absolute URL the gateway sends the customer back to.
   * @returns What to hand the browser to (see `redirectToGateway`), or null when the attempt failed
   * ({@link error} holds the sentence to show).
   */
  const startGatewayPayment = async (
    invoiceId: string,
    module: string,
    returnUrl: string
  ): Promise<GatewayStart | null> => {
    error.value = ''
    submitting.value = true
    try {
      const start = await billing.startInvoiceGatewayPayment(invoiceId, module, returnUrl)
      if (!isSafeGatewayStart(start)) {
        // An address the browser must not follow is a failed start, not a destination.
        error.value = translate('checkout.errors.generic')
        submitting.value = false
        return null
      }
      return start
    } catch (e: unknown) {
      error.value = apiErrorMessage(e)
      submitting.value = false
      return null
    }
  }

  /**
   * Chooses the manual bank transfer for the invoice. On success the invoice is PaymentPending, its bank details are in
   * {@link bankTransfer} and the page shows them; a refusal leaves its sentence in {@link error}.
   *
   * @param invoiceId - Invoice to pay by bank transfer.
   * @returns True when the transfer was chosen (or already was).
   */
  const selectBankTransfer = async (invoiceId: string): Promise<boolean> => {
    error.value = ''
    submitting.value = true
    try {
      bankTransfer.value = await billing.selectBankTransfer(invoiceId)
      bankTransferError.value = ''
      if (invoice.value) {
        invoice.value = { ...invoice.value, status: InvoiceStatus.PaymentPending, isBankTransferPending: true }
      }
      return true
    } catch (e: unknown) {
      error.value = apiErrorMessage(e)
      return false
    } finally {
      submitting.value = false
    }
  }

  /** True while an invoice PDF is being downloaded. */
  const pdfDownloading = ref(false)

  /** The sentence for a failed PDF download; empty when the last one went through. */
  const pdfError = ref('')

  /**
   * Fetches an invoice's PDF and hands it to `deliver`, the one flow behind downloading and printing it.
   *
   * @param id - Invoice id.
   * @param deliver - What to do with the PDF once it is read.
   * @returns Nothing; a refusal leaves its sentence in {@link pdfError}.
   */
  const deliverInvoicePdf = async (id: string, deliver: (pdf: Blob) => void): Promise<void> => {
    pdfDownloading.value = true
    pdfError.value = ''
    try {
      deliver(await billing.fetchInvoicePdf(id))
    } catch (e: unknown) {
      pdfError.value = apiErrorMessage(e)
    } finally {
      pdfDownloading.value = false
    }
  }

  /**
   * Downloads an invoice as a PDF and hands it to the browser as `invoice-{id}.pdf`.
   *
   * @param id - Invoice id.
   * @returns Nothing; a refusal leaves its sentence in {@link pdfError}.
   */
  const downloadInvoicePdf = (id: string): Promise<void> => deliverInvoicePdf(id, (pdf) => saveBlob(pdf, `invoice-${id}.pdf`))

  /**
   * Opens an invoice's PDF in the browser's print flow.
   *
   * @param id - Invoice id.
   * @returns Nothing; a refusal leaves its sentence in {@link pdfError}.
   */
  const printInvoicePdf = (id: string): Promise<void> => deliverInvoicePdf(id, printBlob)

  return {
    invoice,
    invoiceLoading,
    pdfDownloading,
    pdfError,
    downloadInvoicePdf,
    printInvoicePdf,
    invoiceError,
    gatewayMethods,
    optionsError,
    hostedGatewayModule,
    bankTransferOffered,
    bankTransfer,
    bankTransferError,
    loadBankTransfer,
    selectBankTransfer,
    loadInvoice,
    loadPaymentOptions,
    verifyGatewayPayment,
    verifiedOrderNumber,
    verifiedFailureReason,
    submitting,
    error,
    reset,
    clearError,
    startGatewayPayment
  }
})
