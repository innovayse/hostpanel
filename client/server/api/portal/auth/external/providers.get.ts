/**
 * GET /api/portal/auth/external/providers
 *
 * Lists the identity providers the operator offers for signing in. Anonymous: the sign-in page
 * asks before any session exists.
 *
 * @module server/api/portal/auth/external/providers.get
 */

import type { ExternalProvider } from '~/types/externalprovider'

export default defineEventHandler(async (event) => {
  return await internalApiCall<ExternalProvider[]>(event, '/auth/external/providers', { anonymous: true })
})
