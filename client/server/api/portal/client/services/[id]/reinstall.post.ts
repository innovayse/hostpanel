/**
 * POST /api/portal/client/services/:id/reinstall
 * Reinstalls the hosting account of the service from its package, when its product allows a client to. Takes no body; the
 * backend checks the ownership and the product and answers its own refusal.
 *
 * @module server/api/portal/client/services/[id]/reinstall.post
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/reinstall`, {
    method: HttpMethod.Post,
  })
})
