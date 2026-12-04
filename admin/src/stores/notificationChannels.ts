/**
 * Pinia store for the notification channels.
 *
 * It is the only caller of `useNotificationChannelsApi`. A refusal becomes the API sentence in `error` (a failed read),
 * `historyError` (a failed read of the delivery history) or `actionError` (a failed save, test or retry).
 */

import { defineStore } from 'pinia'
import { ref } from 'vue'
import { useNotificationChannelsApi } from '@/composables/apis/useNotificationChannelsApi'
import { runAction } from '@/lib/runAction'
import type {
  NotificationChannel,
  NotificationChannelSettings,
  NotificationDelivery,
  NotificationDeliveryStatus,
  NotificationTestResult,
} from '@/types/notificationChannel'

/** Rows per page of the delivery history. */
export const DELIVERY_PAGE_SIZE = 25

/** Holds the installed channels, saves one channel's choices, sends a test message and pages the delivery history. */
export const useNotificationChannelsStore = defineStore('notification-channels', () => {
  const api = useNotificationChannelsApi()

  /** The installed channels. */
  const channels = ref<NotificationChannel[]>([])

  /** Every event kind a channel may receive. */
  const kinds = ref<string[]>([])

  /** Every event kind a channel may send to clients. */
  const clientKinds = ref<string[]>([])

  /** Every language a channel may write in. */
  const locales = ref<string[]>([])

  /** True once the first read has finished, so an empty list is told apart from a list not read yet. */
  const loaded = ref(false)

  /** True while the channels are being read. */
  const loading = ref(false)

  /** Id of the channel being saved, null when none is. */
  const savingId = ref<string | null>(null)

  /** Id of the channel a test message is being sent through, null when none is. */
  const testingId = ref<string | null>(null)

  /** The delivery history rows of the current page. */
  const deliveries = ref<NotificationDelivery[]>([])

  /** Current page of the delivery history, starting at 1. */
  const page = ref(1)

  /** Number of deliveries over all pages of the current narrowing. */
  const totalCount = ref(0)

  /** The channel the history is narrowed to; null for every channel. */
  const pluginFilter = ref<string | null>(null)

  /** The status the history is narrowed to; null for every status. */
  const statusFilter = ref<NotificationDeliveryStatus | null>(null)

  /** True while the delivery history is being read. */
  const historyLoading = ref(false)

  /** Id of the delivery being queued again, null when none is. */
  const retryingId = ref<number | null>(null)

  /** Sentence for the last failed read of the delivery history, null when none. */
  const historyError = ref<string | null>(null)

  /** Sentence for the last failed read, null when none. */
  const error = ref<string | null>(null)

  /** Sentence for the last failed save or test, null when none. */
  const actionError = ref<string | null>(null)

  /**
   * Reads the channels.
   *
   * @returns Promise that resolves when the read is over; a refusal is left in `error`.
   */
  const fetchChannels = async (): Promise<void> => {
    loading.value = true
    const result = await runAction(error, api.list)
    loading.value = false
    if (result.ok) {
      channels.value = result.value.channels
      kinds.value = result.value.kinds
      clientKinds.value = result.value.clientKinds
      locales.value = result.value.locales
      loaded.value = true
    }
  }

  /**
   * Saves one channel's choices, then reads the channels back so the screen shows what the API stored.
   *
   * @param pluginId - Id of the channel's plugin.
   * @param settings - The language, the event kinds and the client choices to store.
   * @returns True when saved; false when refused (see `actionError`).
   */
  const save = async (pluginId: string, settings: NotificationChannelSettings): Promise<boolean> => {
    savingId.value = pluginId
    const result = await runAction(actionError, () => api.update(pluginId, settings))
    savingId.value = null
    if (result.ok) {
      await fetchChannels()
    }
    return result.ok
  }

  /**
   * Sends a test message through one channel.
   *
   * @param pluginId - Id of the channel's plugin.
   * @returns How the delivery ended; null when the request was refused (see `actionError`).
   */
  const sendTest = async (pluginId: string): Promise<NotificationTestResult | null> => {
    testingId.value = pluginId
    const result = await runAction(actionError, () => api.sendTest(pluginId))
    testingId.value = null
    return result.ok ? result.value : null
  }

  /**
   * Reads the current page of the delivery history under the current narrowing.
   *
   * @returns Promise that resolves when the read is over; a refusal is left in `historyError`.
   */
  const fetchDeliveries = async (): Promise<void> => {
    historyLoading.value = true
    const result = await runAction(historyError, () =>
      api.listDeliveries({
        page: page.value,
        pageSize: DELIVERY_PAGE_SIZE,
        pluginId: pluginFilter.value ?? undefined,
        status: statusFilter.value ?? undefined,
      }),
    )
    historyLoading.value = false
    if (result.ok) {
      deliveries.value = result.value.items
      totalCount.value = result.value.totalCount
    }
  }

  /**
   * Narrows the history to a channel and a status, back on the first page, and reads it.
   *
   * @param pluginId - The channel to keep, null for every channel.
   * @param status - The status to keep, null for every status.
   * @returns Promise that resolves when the read is over.
   */
  const setFilters = async (pluginId: string | null, status: NotificationDeliveryStatus | null): Promise<void> => {
    pluginFilter.value = pluginId
    statusFilter.value = status
    page.value = 1
    await fetchDeliveries()
  }

  /**
   * Moves the history to another page and reads it.
   *
   * @param next - Page number, starting at 1.
   * @returns Promise that resolves when the read is over.
   */
  const setPage = async (next: number): Promise<void> => {
    page.value = next
    await fetchDeliveries()
  }

  /**
   * Queues one delivery again, then reads the current page back.
   *
   * @param id - Id of the delivery.
   * @returns True when queued; false when refused (see `actionError`).
   */
  const retryDelivery = async (id: number): Promise<boolean> => {
    retryingId.value = id
    const result = await runAction(actionError, () => api.retryDelivery(id))
    retryingId.value = null
    if (result.ok) {
      await fetchDeliveries()
    }
    return result.ok
  }

  return {
    channels, kinds, clientKinds, locales, loaded, loading, savingId, testingId, error, actionError,
    deliveries, page, pageSize: DELIVERY_PAGE_SIZE, totalCount, pluginFilter, statusFilter, historyLoading, retryingId, historyError,
    fetchChannels, save, sendTest, fetchDeliveries, setFilters, setPage, retryDelivery,
  }
})
