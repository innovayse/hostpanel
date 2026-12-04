/**
 * Endpoints of the public status page: the overview, the uptime history and the incident history.
 * All three are anonymous.
 *
 * Stateless by contract: no `ref`, no `computed`, no caching; `useStatusPage` keeps the state.
 *
 * @module composables/apis/useStatusApi
 */

import { apiFetch } from '~/composables/useApi'
import type { StatusIncident, StatusOverview, StatusUptime, StatusUptimeWindow } from '~/types/statuspage'

/**
 * The `/api/portal/public/status` surface, one function per endpoint.
 *
 * @returns The status page endpoint functions.
 */
export const useStatusApi = () => {
  /**
   * Reads the overall state, every component by group and the open incidents.
   *
   * @returns The overview.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchOverview = (): Promise<StatusOverview> =>
    apiFetch<StatusOverview>('/api/portal/public/status')

  /**
   * Reads the uptime of every component over a window.
   *
   * @param days - The window.
   * @returns The uptime figures with their daily series.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchUptime = (days: StatusUptimeWindow): Promise<StatusUptime> =>
    apiFetch<StatusUptime>('/api/portal/public/status/uptime', { query: { days } })

  /**
   * Reads the incidents announced within the last days, open and resolved, newest first.
   *
   * @param days - How many days back to look.
   * @returns The incidents with their timelines.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchIncidents = (days: number): Promise<StatusIncident[]> =>
    apiFetch<StatusIncident[]>('/api/portal/public/status/incidents', { query: { days } })

  return { fetchOverview, fetchUptime, fetchIncidents }
}
