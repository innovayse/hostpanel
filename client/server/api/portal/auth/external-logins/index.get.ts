/**
 * GET /api/portal/auth/external-logins
 *
 * Reads how the signed-in account can sign in: whether it has a password and which external
 * logins are linked. Requires an authenticated client session.
 *
 * @module server/api/portal/auth/external-logins/index.get
 */

import type { ExternalLoginList } from '~/types/externalloginlist'

export default defineEventHandler(async (event) => {
  return await internalApiCall<ExternalLoginList>(event, '/auth/me/external-logins')
})
