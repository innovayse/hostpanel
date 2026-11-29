/**
 * The address of the sign-on service's end-session page, which ends the identity provider's own
 * session and sends the browser back to the portal. Built in one place for the store's top-level
 * sign-out and for the session route, so both send the same shape.
 *
 * @module utils/ssoEndSession
 */

/** The end-session path on the sign-on service, relative to its public address. */
const SSO_END_SESSION_PATH = '/connect/endsession'

/** The query parameter that names the page the sign-on service returns to after sign-out. */
const POST_LOGOUT_REDIRECT_QUERY = 'post_logout_redirect_uri'

/**
 * Builds the end-session address that returns to a page of the portal.
 *
 * @param ssoPublicUrl - The public address of the sign-on service.
 * @param returnTo - The absolute portal address to land on, such as `https://host.example/ru/client/login`.
 * @returns The end-session address carrying the return address.
 */
export const ssoEndSessionUrl = (ssoPublicUrl: string, returnTo: string): string =>
  `${ssoPublicUrl}${SSO_END_SESSION_PATH}?${POST_LOGOUT_REDIRECT_QUERY}=${encodeURIComponent(returnTo)}`
