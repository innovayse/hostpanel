/**
 * Pinia store for the payer of one invoice: reading it and saving a changed one.
 *
 * URLs and transport belong to {@link useBillingApi}; this store owns only the state.
 *
 * @module stores/invoicepayer
 */

import { defineStore } from 'pinia'
import { useBillingApi } from '~/composables/apis/useBillingApi'
import { apiErrorMessage, apiFieldErrors } from '~/lib/errorHandler'
import type { ContactPerson } from '~/types/contactperson'
import type { InvoicePayer } from '~/types/invoicepayer'

/**
 * The payer of the invoice on screen.
 *
 * @returns The state and the actions that change it.
 */
export const useInvoicePayerStore = defineStore('invoicePayer', () => {
  const billing = useBillingApi()

  /** The invoice's payer answer; null until read or after a failed read. */
  const info = ref<InvoicePayer | null>(null)

  /** The sentence for a failed read; empty when there is none. */
  const loadError = ref('')

  /** Whether a save is in flight. */
  const saving = ref(false)

  /** The sentence for the last refused save; empty when there is none. */
  const saveError = ref('')

  /** Field refusals of the last refused save, keyed by path such as `payer.phone`. */
  const fieldErrors = ref<Record<string, string>>({})

  /** Number of the latest read; an earlier one that answers later belongs to another invoice and is dropped. */
  let reads = 0

  /**
   * Reads the payer of one invoice.
   *
   * @param id - Invoice id.
   * @returns Nothing; a failure leaves {@link info} null and {@link loadError} holding the sentence.
   */
  const load = async (id: string): Promise<void> => {
    const read = ++reads
    info.value = null
    loadError.value = ''
    saving.value = false
    saveError.value = ''
    fieldErrors.value = {}
    try {
      const answer = await billing.fetchInvoicePayer(id)
      if (read === reads) {
        info.value = answer
      }
    } catch (e: unknown) {
      if (read === reads) {
        loadError.value = apiErrorMessage(e)
      }
    }
  }

  /** Drops the last refused save, so a reopened or cancelled form starts clean. */
  const clearRefusal = (): void => {
    saveError.value = ''
    fieldErrors.value = {}
  }

  /**
   * Records the payer of one invoice.
   *
   * @param id - Invoice id.
   * @param payer - The person to record.
   * @returns True when saved; false leaves {@link saveError} and {@link fieldErrors} holding the reason, or means
   * another invoice was read meanwhile and the answer was dropped.
   */
  const save = async (id: string, payer: ContactPerson): Promise<boolean> => {
    const read = reads
    saving.value = true
    clearRefusal()
    try {
      await billing.updateInvoicePayer(id, payer)
      if (read !== reads) {
        return false
      }
      if (info.value) {
        info.value = { ...info.value, payer: { ...payer } }
      }
      return true
    } catch (e: unknown) {
      if (read !== reads) {
        return false
      }
      saveError.value = apiErrorMessage(e)
      fieldErrors.value = apiFieldErrors(e)
      return false
    } finally {
      if (read === reads) {
        saving.value = false
      }
    }
  }

  return { info, loadError, saving, saveError, fieldErrors, load, save, clearRefusal }
})
