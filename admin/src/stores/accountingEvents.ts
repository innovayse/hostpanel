/**
 * Pinia store for the failed accounting deliveries.
 *
 * It is the only caller of `useAccountingEventsApi`; a refusal becomes the API sentence in `error`.
 */

import { defineStore } from 'pinia'
import { ref } from 'vue'
import { useAccountingEventsApi } from '@/composables/apis/useAccountingEventsApi'
import { DEFAULT_PAGE_SIZE } from '@/lib/limits'
import { runAction } from '@/lib/runAction'
import type { FailedAccountingEvent } from '@/types/accountingevent'

/** Lists the failed accounting deliveries one page at a time and retries them. */
export const useAccountingEventsStore = defineStore('accounting-events', () => {
  const api = useAccountingEventsApi()

  /** Events of the current page. */
  const events = ref<FailedAccountingEvent[]>([])

  /** Total number of failed events matching the search, across all pages. */
  const totalCount = ref(0)

  /** Items per page. */
  const pageSize = ref(DEFAULT_PAGE_SIZE)

  /** True while the list is loading. */
  const loading = ref(false)

  /** Sentence for the last failed load, null when none. */
  const error = ref<string | null>(null)

  /** Sentence for the last refused retry, null when none; separate from `error` so a refusal never replaces the list. */
  const retryError = ref<string | null>(null)

  /**
   * Loads one page of failed deliveries. The page and the search come from the list's address, so the store keeps no
   * copy of them.
   *
   * @param page - Page number (1-based).
   * @param search - Plugin id to narrow by; empty for none.
   * @returns Promise that resolves when the page is loaded.
   */
  const fetchPage = async (page: number, search?: string): Promise<void> => {
    loading.value = true
    const result = await runAction(error, () => api.listFailed(search?.trim(), page, pageSize.value))
    loading.value = false
    if (result.ok) {
      events.value = result.value.items
      totalCount.value = result.value.totalCount
    }
  }

  /**
   * Asks for another delivery attempt of a failed event. A refusal is written to `retryError`.
   *
   * @param id - The event id.
   * @returns True when the retry was accepted.
   */
  const retry = async (id: number): Promise<boolean> => {
    const result = await runAction(retryError, () => api.retry(id))
    return result.ok
  }

  return { events, totalCount, pageSize, loading, error, retryError, fetchPage, retry }
})
