/**
 * PUT /api/portal/client/notification-consents
 * Gives or withdraws the client's consent for one kind of address via the C# backend.
 *
 * Only `addressKind` and `granted` are forwarded, so nothing else in the body reaches the backend;
 * a kind that is not a known one, or a `granted` that is not a boolean, is refused here with 400.
 *
 * @module server/api/portal/client/notification-consents.put
 */

import { HttpMethod } from '~/types/httpmethod'
import { NotificationAddressKind } from '~/types/notificationaddresskind'
import type { NotificationConsent } from '~/types/notificationconsent'
import type { NotificationConsentUpdate } from '~/types/notificationconsentupdate'

/** The code of the BFF's own refusal of a malformed body. */
const BAD_BODY = 'BAD_BODY'

/** The kinds of address the backend knows. */
const KINDS: readonly string[] = Object.values(NotificationAddressKind)

/** Forwards the consent change and answers with the consents as they are after it. */
export default defineEventHandler(async (event) => {
  const body = await readBody<Partial<NotificationConsentUpdate> | null>(event)

  if (typeof body?.addressKind !== 'string' || !KINDS.includes(body.addressKind) || typeof body.granted !== 'boolean') {
    throw createError({ statusCode: 400, data: { code: BAD_BODY } })
  }

  const update: NotificationConsentUpdate = { addressKind: body.addressKind, granted: body.granted }

  return await internalApiCall<NotificationConsent[]>(event, '/clients/me/notification-consents', {
    method: HttpMethod.Put,
    body: update,
  })
})
