/**
 * DELETE /api/portal/client/users/invitations/:id
 * Withdraws an invitation to the authenticated client account via the C# backend.
 *
 * @module server/api/portal/client/users/invitations/[id].delete
 */

import { HttpMethod } from '~/types/httpmethod'

/** Forwards the request to the backend and answers with what it returned. */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<Record<string, unknown>>(event, `/me/users/invitations/${id}`, {
    method: HttpMethod.Delete,
  })
})
