/**
 * POST /api/portal/auth/sso/logout
 *
 * Ends the server-side session (the stored tokens and the cookies), then redirects to the SSO
 * end-session endpoint.
 *
 * @module server/api/portal/auth/sso/logout.post
 */

import { endSession } from '~/server/utils/portal-session'
import { requireSsoSetting } from '~/server/utils/requireSsoSetting'
import { ssoEndSessionUrl } from '~/utils/ssoEndSession'

export default defineEventHandler(async (event) => {
  const config = useRuntimeConfig()
  // Fail closed before the session is cleared: without an SSO address there is no end-session page to go to.
  const ssoPublicUrl = requireSsoSetting(config.public.ssoPublicUrl)

  await endSession(event)

  const baseUrl = config.public.baseUrl || getRequestURL(event).origin
  // A POST carries no page or language, so the return is the site address itself.
  return sendRedirect(event, ssoEndSessionUrl(ssoPublicUrl, baseUrl), 302)
})
