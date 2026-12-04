/**
 * Reading what the external sign-in callback leaves in the address of the page it returns to.
 *
 * @module utils/externalSignIn
 */

import {
  EXTERNAL_ERROR_CODES,
  EXTERNAL_ERROR_FALLBACK_KEY,
  EXTERNAL_TWO_FACTOR_FRAGMENT_KEY
} from '~/constants/externalSignIn'

/**
 * Chooses the locale key of the sentence for an error code.
 *
 * @param code - The `externalError` query value as it arrived.
 * @returns The key of the code's sentence; the generic one for an unknown or missing code.
 */
export const externalErrorKey = (code: unknown): string =>
  typeof code === 'string' && EXTERNAL_ERROR_CODES.includes(code)
    ? `client.externalLogin.errors.${code}`
    : EXTERNAL_ERROR_FALLBACK_KEY

/**
 * Reads the pending two-factor token from a URL fragment.
 *
 * @param hash - `location.hash`, with or without the leading `#`.
 * @returns The token, or an empty string when the fragment carries none.
 */
export const externalTwoFactorToken = (hash: string): string =>
  new URLSearchParams(hash.replace(/^#/, '')).get(EXTERNAL_TWO_FACTOR_FRAGMENT_KEY) ?? ''
