/**
 * PUT /api/portal/client/domains/:id/contacts
 * Replaces the administrative, technical and financial contacts of a domain via the C# backend.
 *
 * Body: { administrative, technical, financial }, each { firstName, lastName, phone, email },
 * forwarded as is.
 */

import { HttpMethod } from '~/types/httpmethod'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  const body = await readBody(event)
  return await internalApiCall<Record<string, unknown>>(event, `/me/domains/${id}/contacts`, {
    method: HttpMethod.Put,
    body,
  })
})
