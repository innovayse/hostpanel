/**
 * POST /api/portal/client/services/:id/server/start
 * Runs the `start` power action on the service's virtual server. No body is read or forwarded; the
 * backend decides whether the service allows it and answers its own refusal sentence otherwise.
 *
 * @module server/api/portal/client/services/[id]/server/start.post
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  await internalApiCall<unknown>(event, `/me/services/${id}/server/start`, { method: HttpMethod.Post })
  setResponseStatus(event, 204)
  return null
})
