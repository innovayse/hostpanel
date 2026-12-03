/**
 * GET /api/portal/auth/external/:providerKey/callback
 *
 * Where the identity provider returns the browser (query parameters). Completes the sign-in or link
 * with the backend and redirects; it never answers with a body.
 *
 * @module server/api/portal/auth/external/[providerKey]/callback.get
 */

import { RouteParamKind } from '~/types/routeparamkind'
import { completeExternalCallback, toParameterMap } from '~/server/utils/externalCallback'

export default defineEventHandler(async (event) => {
  const providerKey = requireRouteParam(event, 'providerKey', RouteParamKind.Identifier)
  return await completeExternalCallback(event, providerKey, toParameterMap(getQuery(event)))
})
