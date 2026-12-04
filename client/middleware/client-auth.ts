/**
 * Client area route middleware
 *
 * Protects all /client/* routes except /client/login and /client/register.
 * Uses the `authed` cookie (non-httpOnly) which is readable on both
 * server and client, avoiding SSR/hydration mismatches.
 *
 * Applied via `definePageMeta({ middleware: 'client-auth' })` on each page.
 */

import { CLIENT_DASHBOARD_PATH, RETURN_TO_QUERY, SSO_AUTHORIZE_PATH } from '~/constants/clientRoutes'
import { AuthMode } from '~/types/authmode'
import { isPublicClientPath, loginPathWithReturn } from '~/utils/returnPath'
import { SessionCookie } from '~/constants/sessionCookie'

export default defineNuxtRouteMiddleware((to) => {
  // useCookie works on server (reads from request headers) AND client (document.cookie)
  // authed is non-httpOnly so it's accessible in both environments
  const authed = useCookie(SessionCookie.Authed)

  const isPublic = isPublicClientPath(to.path)

  const config = useRuntimeConfig()

  /** Builds a path in the active language, so a redirect keeps the language the visitor came in. */
  const localePath = useLocalePath()

  // Not logged in
  if (!authed.value) {
    if (config.public.authMode === AuthMode.Sso) {
      // SSO mode: always go straight to SSO (skips "Continue with single sign-on" page).
      // The SSO decides: show login (no session) or chooser (has accounts).
      if (to.path !== SSO_AUTHORIZE_PATH) {
        // The deployment's own origin: the configured public address, else the one this request came in
        // on. Behind a proxy that is the forwarded host/proto, not the container's own address;
        // In the browser `useRequestURL` is the page's own origin.
        const baseUrl = config.public.baseUrl
          || useRequestURL({ xForwardedHost: true, xForwardedProto: true }).origin
        // The page asked for travels as `returnTo`: the visitor comes back to it, and its language
        // prefix is the language the sign-in pages are shown in.
        const params = new URLSearchParams({ [RETURN_TO_QUERY]: to.fullPath })
        return navigateTo(`${baseUrl}${SSO_AUTHORIZE_PATH}?${params}`, { external: true, replace: true })
      }
    } else if (!isPublic) {
      // Local mode: redirect to login page
      return navigateTo(localePath(loginPathWithReturn(to.fullPath)))
    }
    return
  }

  // Already logged in + trying to access login/register → redirect to dashboard
  if (isPublic) {
    return navigateTo(localePath(CLIENT_DASHBOARD_PATH))
  }
})
