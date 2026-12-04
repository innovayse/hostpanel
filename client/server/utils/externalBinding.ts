/**
 * The binding cookie of an external sign-in round trip.
 *
 * The backend answers a start or link call with a binding token that ties the provider's return to
 * the browser that began it. The browser must present it back on the callback, and the callback can
 * be a cross-site form post, so the cookie is `SameSite=None`; the `__Host-` prefix pins it to this
 * origin (Secure, path `/`, no Domain). It is HttpOnly: no script ever reads it.
 *
 * @module server/utils/externalBinding
 */

import type { H3Event } from 'h3'

/** Name of the binding cookie. */
export const EXTERNAL_BINDING_COOKIE = '__Host-hp_ext_bind'

/** Lifetime of the binding cookie, in seconds. */
export const EXTERNAL_BINDING_MAX_AGE = 600

/**
 * The attributes the binding cookie is written and cleared with; both must match for a clear to work.
 *
 * @param maxAge - Lifetime in seconds (0 when clearing).
 * @returns The cookie options.
 */
const bindingCookieOptions = (maxAge: number) => ({
  maxAge,
  httpOnly: true,
  secure: true,
  sameSite: 'none' as const,
  path: '/',
})

/**
 * Stores the binding token in the browser.
 *
 * @param event - The incoming request.
 * @param bindingToken - The token the backend issued.
 */
export const setBindingCookie = (event: H3Event, bindingToken: string): void => {
  setCookie(event, EXTERNAL_BINDING_COOKIE, bindingToken, bindingCookieOptions(EXTERNAL_BINDING_MAX_AGE))
}

/**
 * Reads the binding token the browser presented.
 *
 * @param event - The incoming request.
 * @returns The token, or null when the browser sent none.
 */
export const readBindingCookie = (event: H3Event): string | null =>
  getCookie(event, EXTERNAL_BINDING_COOKIE) ?? null

/**
 * Removes the binding cookie; it serves exactly one callback.
 *
 * @param event - The incoming request.
 */
export const clearBindingCookie = (event: H3Event): void => {
  deleteCookie(event, EXTERNAL_BINDING_COOKIE, bindingCookieOptions(0))
}
