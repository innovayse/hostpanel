/**
 * POST /api/portal/auth/external/:providerKey/callback
 *
 * Where an identity provider returns the browser with a `form_post` (an urlencoded form). Completes
 * the sign-in or link with the backend and redirects (303, so the browser follows with a GET); it
 * never answers with a body. Exempt from the custom-header CSRF check, because a provider cannot set
 * it: the binding cookie and the provider's `state` are the proof the browser began this round trip.
 *
 * @module server/api/portal/auth/external/[providerKey]/callback.post
 */

import type { ExternalCallbackResult } from '~/types/externalcallbackresult'
import { HttpMethod } from '~/types/httpmethod'
import { RouteParamKind } from '~/types/routeparamkind'
import { completeExternalCallback, toParameterMap } from '~/server/utils/externalCallback'

export default defineEventHandler(async (event) => {
  const providerKey = requireRouteParam(event, 'providerKey', RouteParamKind.Identifier)
  const form: unknown = await readBody(event)
  const parameters = toParameterMap(form)
  return await completeExternalCallback(event, providerKey, bindingToken =>
    internalApiCall<ExternalCallbackResult>(event, `/auth/external/${providerKey}/complete`, {
      method: HttpMethod.Post,
      body: { parameters, bindingToken },
      anonymous: true
    }))
})
