/**
 * PUT /api/portal/client/invoices/:id/payer
 * Records who pays the order behind the signed-in client's invoice via the C# backend. Body: `{ payer }`.
 * The invoice id is the route's; the client comes from the session.
 * Requires an authenticated client session.
 *
 * @module server/api/portal/client/invoices/[id]/payer.put
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  const body = await readBody<Record<string, unknown>>(event)
  return await internalApiCall<undefined>(event, `/me/invoices/${id}/payer`, {
    method: HttpMethod.Put,
    body: { payer: body.payer },
  })
})
