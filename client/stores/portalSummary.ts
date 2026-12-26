/**
 * Pinia store for the counts the client layout shows on every page: the bell's entries and the side menu's badges.
 *
 * The counts come from one cheap request (`GET /api/portal/client/summary`) the layout makes when it mounts, so they never
 * depend on which page happened to load which list. Actions that change them (paying an invoice, opening a ticket, setting
 * up a service) call {@link refresh}. Each count is null when the person's permissions do not cover its section.
 *
 * URLs and transport belong to {@link useClientApi}.
 *
 * @module stores/portalSummary
 */

import { defineStore } from 'pinia'
import { useClientApi } from '~/composables/apis/useClientApi'
import { apiErrorMessage } from '~/lib/errorHandler'
import { useClientStore } from '~/stores/client'

/** The counts the portal's bell and side menu show; a count is null where the person may not see the section. */
export interface PortalSummary {
  /** Client-visible invoices awaiting payment (unpaid, overdue or a payment not arrived yet). */
  unpaidInvoices: number | null
  /** Every service on the account. */
  services: number | null
  /** Pending services the client still sets up. */
  servicesAwaitingSetup: number | null
  /** Every domain on the account. */
  domains: number | null
  /** Domains past their expiry or close to it. */
  domainsExpiringSoon: number | null
  /** Tickets that are not closed. */
  openTickets: number | null
}

/** Every count empty: what a person with no client record sees, who has nothing to count. */
const NOTHING: PortalSummary = {
  unpaidInvoices: null,
  services: null,
  servicesAwaitingSetup: null,
  domains: null,
  domainsExpiringSoon: null,
  openTickets: null
}

/**
 * Summary state for the client layout.
 *
 * @returns The counts, their load state and the actions that read them.
 */
export const usePortalSummaryStore = defineStore('portalSummary', () => {
  const api = useClientApi()
  const client = useClientStore()

  /** The counts; null until the first successful read. */
  const summary = ref<PortalSummary | null>(null)

  /** Whether a read is in flight. */
  const loading = ref(false)

  /** The sentence for the last failed read; empty when the last read succeeded or none was made. */
  const error = ref('')

  /** The read in flight, shared so overlapping callers send one request. */
  let pending: Promise<PortalSummary | null> | null = null

  /** Whether the counts are known: the last read succeeded. Only then may the bell say nothing needs the person. */
  const loaded = computed<boolean>(() => summary.value !== null && error.value === '')

  /**
   * Reads the counts. A failure keeps the last counts on screen and leaves the sentence in {@link error}.
   *
   * @returns The counts; null when they could not be read.
   */
  const load = (): Promise<PortalSummary | null> => {
    if (pending) {
      return pending
    }
    loading.value = true
    error.value = ''
    pending = (async () => {
      try {
        // An identity with no client record has nothing to count; the API would refuse the request.
        summary.value = (await client.isCustomerAccount()) ? await api.fetchSummary() : { ...NOTHING }
      } catch (e: unknown) {
        error.value = apiErrorMessage(e)
      } finally {
        loading.value = false
        pending = null
      }
      return error.value ? null : summary.value
    })()
    return pending
  }

  /**
   * Reads the counts again after an action changed them. A no-op until the layout has read them once, so a page that
   * runs outside the client layout sends nothing.
   *
   * @returns Nothing.
   */
  const refresh = async (): Promise<void> => {
    if (summary.value === null && !loading.value && error.value === '') {
      return
    }
    await load()
  }

  return { summary, loading, error, loaded, load, refresh }
})
