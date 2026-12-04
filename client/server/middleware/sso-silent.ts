/**
 * Server middleware: silent SSO
 *
 * Runs on every request before the page renders.
 * If a person's browser opens a page with no `authed` cookie and we haven't tried silent SSO yet,
 * redirects to SSO with prompt=none (no login screen shown).
 *
 * Only a document navigation is probed: a GET (never HEAD) that the browser marks as a document
 * (`Sec-Fetch-Dest: document`) or that asks for HTML, from a user agent that is not a known bot,
 * preview fetcher, monitor or scripted client. Those keep no cookies, so the probe could never
 * finish for them: they would be sent round the redirect again and again. A page that already
 * carries the sign-in prompt flag (`?signin=required`) is not probed again: a browser that refuses
 * cookies loses the probe's transaction cookie, so its callback comes back flagged, and it does not loop.
 *
 * SSO responds:
 *   - Active session  → issues code → callback sets authed → back to same page (logged in, no flash)
 *   - No session      → login_required error → callback returns to the page exactly as it was asked
 *                        for: a guest on a public page sees it as a guest, with no prompt and no added query
 *
 * The probe is skipped while this browser has an interactive sign-in under way (a person typing a
 * password in another tab): the page is shown as it is, and a later navigation probes as usual.
 *
 * An `authuser` query on the page (the account the visitor arrived for) is handed to the probe, which
 * passes it to the identity provider as `login_hint`.
 *
 * A signed-in visitor who opens a page with an `authuser` query is handled before any probe
 * (`redirectForRequestedAccount`): a session of another account is sent to the authorize route with that
 * account as `login_hint` (no `prompt`), and a session of that very account just has the query removed.
 * Both return to the same page without `authuser`, so the answer cannot be asked for twice: a sign-in
 * that comes back as the wrong account lands on an address that no longer carries the query.
 *
 * @module server/middleware/sso-silent
 */

import type { H3Event } from 'h3'
import {
  LOGIN_HINT_QUERY,
  RETURN_TO_QUERY,
  SIGN_IN_PROMPT_QUERY,
  SIGN_IN_PROMPT_VALUE,
  SSO_AUTHORIZE_PATH
} from '~/constants/clientRoutes'
import { AuthMode } from '~/types/authmode'
import { SessionCookie } from '~/constants/sessionCookie'
import { SSO_SILENT_COOKIE_MAX_AGE, cookieOptions, readTokenPayload } from '~/server/utils/auth-cookie'
import { isDocumentNavigation } from '~/server/utils/documentNavigation'
import { readSession } from '~/server/utils/portal-session'
import { hasPendingInteractiveTransaction } from '~/server/utils/signon-transaction'

/**
 * Builds the page address with the `authuser` query removed, every other query kept as it was.
 *
 * @param url - The request path with its query.
 * @returns The same path and query without `authuser`.
 */
const withoutLoginHint = (url: string): string => {
  const [pathname = '', rawQuery = ''] = url.split('?', 2)
  const params = new URLSearchParams(rawQuery)
  params.delete(LOGIN_HINT_QUERY)
  const rest = params.toString()
  return rest ? `${pathname}?${rest}` : pathname
}

/**
 * Whether the signed-in session belongs to the account named by `authuser`. The e-mail claim is
 * compared case-insensitively and the subject exactly; a token that carries neither claim never matches.
 *
 * @param accessToken - The session's access token.
 * @param subject - The session's stored subject, when known.
 * @param requested - The `authuser` value.
 * @returns True when the session is that account's.
 */
const sessionIsAccount = (accessToken: string, subject: string | undefined, requested: string): boolean => {
  const email = readTokenPayload(accessToken)?.['email']
  if (typeof email === 'string' && email.toLowerCase() === requested.toLowerCase()) {
    return true
  }
  return subject !== undefined && subject === requested
}

/**
 * Honours `?authuser=` for a visitor who is already signed in. The same account just loses the query
 * (302 to the page without it); another account is sent to the authorize route with `login_hint` and no
 * `prompt`, returning to the page without the query.
 *
 * @param event - The page request.
 * @param url - The request path with its query.
 * @param requested - The `authuser` value.
 * @returns True when a redirect was sent; false when there is no session (the silent probe then applies).
 */
const redirectForRequestedAccount = async (event: H3Event, url: string, requested: string): Promise<boolean> => {
  const active = await readSession(event)
  if (!active) {
    return false
  }
  const returnTo = withoutLoginHint(url) || '/'
  if (sessionIsAccount(active.session.accessToken, active.session.subject, requested)) {
    await sendRedirect(event, returnTo, 302)
    return true
  }
  const params = new URLSearchParams({ [RETURN_TO_QUERY]: returnTo, [LOGIN_HINT_QUERY]: requested })
  await sendRedirect(event, `${SSO_AUTHORIZE_PATH}?${params}`, 302)
  return true
}

/** Sends a signed-out page navigation through one silent SSO probe. */
export default defineEventHandler(async (event) => {
  // Local-auth mode has its own login flow (client-auth.ts middleware), never applicable to SSO.
  const config = useRuntimeConfig(event)
  if (config.authMode !== AuthMode.Sso) {
    return
  }

  // Only intercept page navigations (not API calls, assets, etc.)
  const url = event.path ?? ''
  // The file test looks at the path only: an `?authuser=` address in the query has dots too.
  const pathname = url.split('?')[0] ?? ''
  if (
    url.startsWith('/api/') ||
    url.startsWith('/_nuxt/') ||
    url.startsWith('/__nuxt') ||
    pathname.includes('.')
  ) {
    return
  }

  if (!isDocumentNavigation(event)) {
    return
  }

  // A signed-in visitor asking for a given account: switch to it, or just drop the query.
  const requested = getQuery(event)[LOGIN_HINT_QUERY]
  if (typeof requested === 'string' && requested.trim()) {
    if (await redirectForRequestedAccount(event, url, requested.trim())) {
      return
    }
  }

  const authed = getCookie(event, SessionCookie.Authed)
  const silentTried = getCookie(event, SessionCookie.SsoSilentTried)

  if (authed || silentTried) {
    return
  }

  const query = getQuery(event)
  // The page a failed probe came back to: probing again would only repeat the answer.
  if (query[SIGN_IN_PROMPT_QUERY] === SIGN_IN_PROMPT_VALUE) {
    return
  }

  // A person is completing a sign-in elsewhere: starting a probe now would only compete with it.
  if (hasPendingInteractiveTransaction(event)) {
    return
  }

  // Mark that we've tried: prevents redirect loop when SSO returns login_required
  setCookie(event, SessionCookie.SsoSilentTried, '1', cookieOptions(SSO_SILENT_COOKIE_MAX_AGE))

  // The page to return to travels in the probe's address; the authorize route seals it into the attempt.
  const probe = new URLSearchParams({ prompt: 'none', [RETURN_TO_QUERY]: url || '/' })
  const loginHint = query[LOGIN_HINT_QUERY]
  if (typeof loginHint === 'string' && loginHint) {
    probe.set(LOGIN_HINT_QUERY, loginHint)
  }
  return sendRedirect(event, `${SSO_AUTHORIZE_PATH}?${probe}`, 302)
})
