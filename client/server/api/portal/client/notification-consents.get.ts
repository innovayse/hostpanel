/**
 * GET /api/portal/client/notification-consents
 * Returns the authenticated client's notification consents, one per kind of address, from the C# backend.
 *
 * @module server/api/portal/client/notification-consents.get
 */

import type { NotificationConsent } from '~/types/notificationconsent'

/** Passes the consents through as the backend sends them. */
export default defineEventHandler(async (event) => {
  return await internalApiCall<NotificationConsent[]>(event, '/clients/me/notification-consents')
})
