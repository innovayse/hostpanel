/**
 * DELETE /api/portal/client/services/:id/cancellation
 * Withdraws the caller's open cancellation request for one of their services via the C# backend,
 * so the service keeps renewing.
 *
 * @module server/api/portal/client/services/[id]/cancellation.delete
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  await internalApiCall<unknown>(event, `/me/services/${id}/cancellation`, { method: HttpMethod.Delete })
  setResponseStatus(event, 204)
  return null
})
