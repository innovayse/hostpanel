/**
 * POST /api/portal/client/users/invitations/:id/resend
 * Mails an invitation again, with a new link, via the C# backend.
 *
 * @module server/api/portal/client/users/invitations/[id]/resend.post
 */

import { HttpMethod } from '~/types/httpmethod'

/** Forwards the request to the backend and answers with what it returned. */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<Record<string, unknown>>(event, `/me/users/invitations/${id}/resend`, {
    method: HttpMethod.Post,
  })
})
