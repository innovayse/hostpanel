/**
 * POST /api/portal/client/services/:id/server/root-password
 * Issues a new root password for the service's virtual server and answers it once. No body is
 * forwarded. The answer holds a secret, so it is marked `no-store` and is never logged here.
 *
 * @module server/api/portal/client/services/[id]/server/root-password.post
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  const secret = await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/server/root-password`, { method: HttpMethod.Post })
  setResponseHeader(event, 'Cache-Control', 'no-store')
  return secret
})
