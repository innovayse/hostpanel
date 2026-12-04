/**
 * POST /api/portal/client/services/:id/upgrade-trial
 * Ends a running free trial and starts paid billing via the C# backend.
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/upgrade-trial`, {
    method: HttpMethod.Post,
  })
})
