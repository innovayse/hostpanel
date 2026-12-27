/**
 * GET /api/portal/client/users/invitations
 * Lists the unaccepted invitations to the authenticated client account via the C# backend.
 *
 * @module server/api/portal/client/users/invitations.get
 */

import type { PendingInvitation } from '~/types/pendinginvitation'

/** Answers with the backend's list. */
export default defineEventHandler(async (event) => {
  return await internalApiCall<PendingInvitation[]>(event, '/me/users/invitations')
})
