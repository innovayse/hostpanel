/**
 * The provider's return to the portal: completes the external sign-in or link with the backend and
 * redirects the browser to where the outcome belongs.
 *
 * Shared by the GET (query) and POST (`form_post`) callback routes. Nothing the provider sent, no
 * code and no token is ever logged.
 *
 * @module server/utils/externalCallback
 */

import type { H3Event } from 'h3'
import { CLIENT_DASHBOARD_PATH, CLIENT_LOGIN_PATH, clientAccountTabPath } from '~/constants/clientRoutes'
import { EXTERNAL_ERROR_QUERY, EXTERNAL_LINKED_QUERY, EXTERNAL_TWO_FACTOR_FRAGMENT_KEY } from '~/constants/externalSignIn'
import { clearBindingCookie, readBindingCookie } from '~/server/utils/externalBinding'
import { startSession } from '~/server/utils/portal-session'
import { AccountTab } from '~/types/accounttab'
import { HttpMethod } from '~/types/httpmethod'
import { isInternalPath } from '~/utils/returnPath'

/** Where a completed link lands when the backend names no page: the account's details tab, where the linked sign-ins are listed. */
const DEFAULT_LINK_RETURN_PATH = clientAccountTabPath(AccountTab.Details)

/** The code shown when the failure carries none the portal can use. */
const GENERIC_ERROR_CODE = 'EXTERNAL_SIGN_IN_UNAUTHORIZED'

/** What the backend answers a completed round trip with. */
interface CompleteResult {
  /** How the round trip ended. */
  outcome: 'SignedIn' | 'TwoFactorRequired' | 'Linked'
  /** Access token of a finished sign-in. */
  accessToken?: string
  /** Lifetime of the access token, in seconds. */
  expiresIn?: number
  /** Token the second-factor step presents with the code. */
  pendingToken?: string
  /** Key of the provider the round trip used. */
  providerKey?: string
  /** Local path to return to. */
  returnPath?: string | null
}

/**
 * Keeps a return path only when it is a path inside this app.
 *
 * @param value - The path the backend named.
 * @param fallback - Used when the value is missing or not a local path.
 * @returns A safe local path.
 */
const localPath = (value: string | null | undefined, fallback: string): string =>
  isInternalPath(value) ? value : fallback

/**
 * Adds a query parameter to a local path, whether or not it already has a query.
 *
 * @param path - A local path.
 * @param key - Parameter name.
 * @param value - Parameter value.
 * @returns The path with the parameter set.
 */
const withParam = (path: string, key: string, value: string): string => {
  const url = new URL(path, 'http://internal.invalid')
  url.searchParams.set(key, value)
  return `${url.pathname}${url.search}${url.hash}`
}

/**
 * Reads the code of a failed backend call, when it is a plain SCREAMING_SNAKE code.
 *
 * @param error - Whatever the call threw.
 * @returns The code, or the generic one.
 */
const errorCode = (error: unknown): string => {
  // legacy-gate: allow: `data.code` is the BFF's own field (server/utils/api.ts), not the backend's old pair
  const code = (error as { data?: { code?: unknown } } | null)?.data?.code
  return typeof code === 'string' && /^[A-Z][A-Z0-9_]{0,63}$/.test(code) ? code : GENERIC_ERROR_CODE
}

/**
 * Completes the round trip and redirects the browser.
 *
 * @param event - The incoming request, with the binding cookie.
 * @param providerKey - Key of the provider, from the route.
 * @param parameters - Every parameter the provider returned, query or form.
 * @returns The redirect response.
 */
export const completeExternalCallback = async (
  event: H3Event,
  providerKey: string,
  parameters: Record<string, string>
): Promise<unknown> => {
  const bindingToken = readBindingCookie(event)
  // The binding serves exactly one callback, whatever its outcome.
  clearBindingCookie(event)
  setResponseHeaders(event, { 'cache-control': 'no-store', 'referrer-policy': 'no-referrer' })

  try {
    const result = await internalApiCall<CompleteResult>(event, `/auth/external/${providerKey}/complete`, {
      method: HttpMethod.Post,
      body: { parameters, bindingToken },
      anonymous: true
    })

    if (result.outcome === 'TwoFactorRequired' && result.pendingToken) {
      return sendRedirect(event, `${CLIENT_LOGIN_PATH}#${EXTERNAL_TWO_FACTOR_FRAGMENT_KEY}=${encodeURIComponent(result.pendingToken)}`, 303)
    }
    if (result.outcome === 'SignedIn' && result.accessToken) {
      await startSession(event, result.expiresIn === undefined
        ? { accessToken: result.accessToken }
        : { accessToken: result.accessToken, expiresIn: result.expiresIn })
      return sendRedirect(event, localPath(result.returnPath, CLIENT_DASHBOARD_PATH), 303)
    }
    if (result.outcome === 'Linked') {
      const target = localPath(result.returnPath, DEFAULT_LINK_RETURN_PATH)
      return sendRedirect(event, withParam(target, EXTERNAL_LINKED_QUERY, result.providerKey ?? providerKey), 303)
    }
    return sendRedirect(event, withParam(CLIENT_LOGIN_PATH, EXTERNAL_ERROR_QUERY, GENERIC_ERROR_CODE), 303)
  } catch (error: unknown) {
    return sendRedirect(event, withParam(CLIENT_LOGIN_PATH, EXTERNAL_ERROR_QUERY, errorCode(error)), 303)
  }
}

/**
 * Turns a parsed query or form into a string map, dropping anything that is not text.
 *
 * @param source - The parsed query or body.
 * @returns Parameter name to value; a repeated parameter keeps its first value.
 */
export const toParameterMap = (source: unknown): Record<string, string> => {
  const map: Record<string, string> = {}
  if (source === null || typeof source !== 'object') {
    return map
  }
  for (const [key, raw] of Object.entries(source as Record<string, unknown>)) {
    const value = Array.isArray(raw) ? raw[0] : raw
    if (typeof value === 'string') {
      map[key] = value
    }
  }
  return map
}
