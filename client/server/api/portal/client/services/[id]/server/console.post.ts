/**
 * POST /api/portal/client/services/:id/server/console
 * Asks the backend for a one-time web console address for the service's virtual server. No body is
 * forwarded. The address is a credential, so the answer is marked `no-store` and is never logged here.
 *
 * @module server/api/portal/client/services/[id]/server/console.post
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  const session = await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/server/console`, { method: HttpMethod.Post })
  setResponseHeader(event, 'Cache-Control', 'no-store')
  return session
})
