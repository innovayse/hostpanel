/**
 * GET /api/portal/auth/external/:providerKey/icon
 *
 * Serves an identity provider's icon from the backend. Anonymous: the sign-in page draws it
 * before any session exists. The icon is supplied by a plugin, so it is served as an image only:
 * never sniffed, and sandboxed should the browser open it as a document.
 *
 * @module server/api/portal/auth/external/[providerKey]/icon.get
 */

import { RouteParamKind } from '~/types/routeparamkind'

export default defineEventHandler(async (event) => {
  const providerKey = requireRouteParam(event, 'providerKey', RouteParamKind.Identifier)

  const file = await internalApiBinaryCall(event, `/auth/external/${providerKey}/icon`)
  setResponseHeaders(event, {
    'content-type': file.contentType,
    'cache-control': file.cacheControl ?? 'public, max-age=3600',
    'x-content-type-options': 'nosniff',
    'content-security-policy': 'sandbox; default-src \'none\'; style-src \'unsafe-inline\''
  })
  return file.body
})
