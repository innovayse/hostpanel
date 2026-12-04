/**
 * POST /api/portal/client/services/trial
 * Starts the signed-in client's free trial of a product via the C# backend.
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const body = await readBody(event)
  return await internalApiCall<number>(event, '/me/services/trial', {
    method: HttpMethod.Post,
    body,
  })
})
