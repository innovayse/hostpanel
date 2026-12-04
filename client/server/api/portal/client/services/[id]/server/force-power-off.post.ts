/**
 * POST /api/portal/client/services/:id/server/force-power-off
 * Runs the `force-power-off` power action on the service's virtual server: the power is cut at once, without a guest shutdown. No
 * body is read or forwarded; the backend decides whether the plugin supports it, the product allows it and the service permits it,
 * and answers its own refusal sentence otherwise.
 *
 * @module server/api/portal/client/services/[id]/server/force-power-off.post
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  await internalApiCall<unknown>(event, `/me/services/${id}/server/force-power-off`, { method: HttpMethod.Post })
  setResponseStatus(event, 204)
  return null
})
