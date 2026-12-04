/**
 * DELETE /api/portal/auth/external-logins/:providerKey
 *
 * Unlinks an external login from the signed-in account; the backend refuses the last way to sign in.
 * Requires an authenticated client session.
 *
 * @module server/api/portal/auth/external-logins/[providerKey].delete
 */

import { HttpMethod } from '~/types/httpmethod'
import { RouteParamKind } from '~/types/routeparamkind'

export default defineEventHandler(async (event) => {
  const providerKey = requireRouteParam(event, 'providerKey', RouteParamKind.Identifier)

  return await internalApiCall<{ providerKey: string }>(event, `/auth/me/external-logins/${providerKey}`, {
    method: HttpMethod.Delete
  })
})
