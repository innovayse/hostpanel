/**
 * One function per endpoint on the notification-channel surface (`/admin/notification-channels`). No state lives here,
 * no error handling.
 *
 * The caller is the notification-channels store, never a `.vue` file.
 */

import { buildQuery, useApi } from '@/composables/useApi'
import { ApiPath } from '@/lib/apiPaths'
import { HttpMethod } from '@/types/http'
import type {
  NotificationChannelSettings,
  NotificationChannelsDocument,
  NotificationDelivery,
  NotificationDeliveryQuery,
  NotificationTestResult,
} from '@/types/notificationChannel'
import type { PaginatedList } from '@/types/paginatedlist'

/**
 * Endpoint functions for the notification-channel surface.
 *
 * @returns One typed function per endpoint the notification-channel screen uses.
 */
export const useNotificationChannelsApi = () => {
  const { request } = useApi()

  /**
   * Reads the channels with the kinds and languages they can be set to.
   *
   * @returns The kinds, the languages and the channels.
   */
  const list = (): Promise<NotificationChannelsDocument> => request<NotificationChannelsDocument>(ApiPath.AdminNotificationChannels)

  /**
   * Replaces the settings of one channel.
   *
   * @param pluginId - Id of the channel's plugin.
   * @param settings - The language, the event kinds and the client choices to store.
   * @returns Nothing; the API answers 204.
   */
  const update = (pluginId: string, settings: NotificationChannelSettings): Promise<void> =>
    request<void>(`${ApiPath.AdminNotificationChannels}/${encodeURIComponent(pluginId)}`, {
      method: HttpMethod.Put,
      body: JSON.stringify(settings),
    })

  /**
   * Sends a test message through one channel.
   *
   * @param pluginId - Id of the channel's plugin.
   * @returns How the delivery ended.
   */
  const sendTest = (pluginId: string): Promise<NotificationTestResult> =>
    request<NotificationTestResult>(`${ApiPath.AdminNotificationChannels}/${encodeURIComponent(pluginId)}/test`, {
      method: HttpMethod.Post,
    })

  /**
   * Reads one page of the delivery history.
   *
   * @param query - The page, the page size and the optional channel and status to keep.
   * @returns The page of deliveries, newest first.
   */
  const listDeliveries = (query: NotificationDeliveryQuery): Promise<PaginatedList<NotificationDelivery>> =>
    request<PaginatedList<NotificationDelivery>>(
      `${ApiPath.AdminNotificationChannels}/deliveries${buildQuery({
        page: query.page,
        pageSize: query.pageSize,
        pluginId: query.pluginId,
        status: query.status,
      })}`,
    )

  /**
   * Queues a failed or skipped delivery again.
   *
   * @param id - Id of the delivery.
   * @returns Nothing; the API answers 204.
   */
  const retryDelivery = (id: number): Promise<void> =>
    request<void>(`${ApiPath.AdminNotificationChannels}/deliveries/${id}/retry`, { method: HttpMethod.Post })

  return { list, update, sendTest, listDeliveries, retryDelivery }
}
