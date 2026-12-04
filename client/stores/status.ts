/**
 * Pinia store for the public status page: the overview, the uptime history and the incident
 * history, each with the sentence of its last failed read.
 *
 * A server-rendered page wraps a load action in `useAsyncData(key, () => status.loadX())` and
 * renders store state, which `@pinia/nuxt` carries from the server render to the browser. URLs and
 * transport belong to {@link useStatusApi}; a page holds no `catch`.
 *
 * @module stores/status
 */

import { defineStore } from 'pinia'
import { useStatusApi } from '~/composables/apis/useStatusApi'
import { apiErrorMessage } from '~/lib/errorHandler'
import type { StatusIncident, StatusOverview, StatusUptime, StatusUptimeWindow } from '~/types/statuspage'

/**
 * Central store for the status page.
 *
 * @returns The status state and the actions that read it.
 */
export const useStatusStore = defineStore('status', () => {
  const api = useStatusApi()

  /** The overall state, the components by group and the open incidents; null until read, and after a failed read. */
  const overview = ref<StatusOverview | null>(null)

  /** The sentence for the last failed overview read; empty when there is none. */
  const overviewError = ref('')

  /** The uptime of every component over the last chosen window; null until read, and after a failed read. */
  const uptime = ref<StatusUptime | null>(null)

  /** The incidents of the history window, newest first; null until read, and after a failed read. */
  const incidents = ref<StatusIncident[] | null>(null)

  /** The sentence for the last failed incident read; empty when there is none. */
  const incidentsError = ref('')

  /**
   * Reads the overview.
   *
   * @returns The overview; null after a failure ({@link overviewError} holds the sentence).
   */
  const loadOverview = async (): Promise<StatusOverview | null> => {
    overviewError.value = ''
    try {
      overview.value = await api.fetchOverview()
    } catch (e: unknown) {
      overview.value = null
      overviewError.value = apiErrorMessage(e)
    }
    return overview.value
  }

  /**
   * Reads the uptime over a window. A failure leaves the bars empty: the page still shows the components.
   *
   * @param days - The window.
   * @returns The uptime; null after a failure.
   */
  const loadUptime = async (days: StatusUptimeWindow): Promise<StatusUptime | null> => {
    try {
      uptime.value = await api.fetchUptime(days)
    } catch {
      uptime.value = null
    }
    return uptime.value
  }

  /**
   * Reads the incident history.
   *
   * @param days - How many days back to look.
   * @returns The incidents; null after a failure ({@link incidentsError} holds the sentence).
   */
  const loadIncidents = async (days: number): Promise<StatusIncident[] | null> => {
    incidentsError.value = ''
    try {
      incidents.value = await api.fetchIncidents(days)
    } catch (e: unknown) {
      incidents.value = null
      incidentsError.value = apiErrorMessage(e)
    }
    return incidents.value
  }

  return { overview, overviewError, uptime, incidents, incidentsError, loadOverview, loadUptime, loadIncidents }
})
