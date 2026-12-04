/**
 * POST /api/portal/auth/external/:providerKey/start
 *
 * Starts a sign-in with an identity provider and answers with the provider's
 * authorization address; the binding token goes into an HttpOnly cookie, not into the answer. Anonymous: no session exists yet.
 *
 * @module server/api/portal/auth/external/[providerKey]/start.post
 */

import { HttpMethod } from '~/types/httpmethod'
import { RouteParamKind } from '~/types/routeparamkind'
import type { ExternalAuthStart } from '~/types/externalauthstart'
import { setBindingCookie } from '~/server/utils/externalBinding'
import { readBodyObject } from '~/server/utils/readBodyObject'

export default defineEventHandler(async (event) => {
  const providerKey = requireRouteParam(event, 'providerKey', RouteParamKind.Identifier)
  const body = await readBodyObject(event)

  const started = await internalApiCall<ExternalAuthStart & { bindingToken: string }>(event, `/auth/external/${providerKey}/start`, {
    method: HttpMethod.Post,
    body,
    anonymous: true
  })

  // The binding ties the provider's return to this browser; the page never sees it.
  setBindingCookie(event, started.bindingToken)
  return { authorizationUrl: started.authorizationUrl }
})
