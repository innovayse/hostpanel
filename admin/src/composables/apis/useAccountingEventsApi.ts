/**
 * One function per endpoint on the API accounting-delivery surface (`/api/billing/accounting-events`). No state lives
 * here, no error handling.
 *
 * The caller is the accounting events store, never a `.vue` file.
 */

import { buildQuery, useApi } from '@/composables/useApi'
import { ApiPath } from '@/lib/apiPaths'
import { HttpMethod } from '@/types/http'
import type { FailedAccountingEvent } from '@/types/accountingevent'
import type { PaginatedList } from '@/types/paginatedlist'

/**
 * Endpoint functions for the failed accounting deliveries.
 *
 * @returns One typed function per accounting events endpoint the admin panel uses.
 */
export const useAccountingEventsApi = () => {
  const { request } = useApi()

  /**
   * Lists one page of the failed deliveries, newest first.
   *
   * @param search - Plugin id to narrow by; empty for none.
   * @param page - Page number (1-based).
   * @param pageSize - Events per page.
   * @returns One page of failed deliveries.
   */
  const listFailed = (search: string | undefined, page: number, pageSize: number): Promise<PaginatedList<FailedAccountingEvent>> =>
    request<PaginatedList<FailedAccountingEvent>>(
      `${ApiPath.BillingAccountingEvents}/failed${buildQuery({ page, pageSize, search })}`,
    )

  /**
   * Asks for another delivery attempt of a failed event.
   *
   * @param id - The event id.
   * @returns Nothing.
   */
  const retry = (id: number): Promise<void> =>
    request<void>(`${ApiPath.BillingAccountingEvents}/${id}/retry`, { method: HttpMethod.Post })

  return { listFailed, retry }
}
