/**
 * Names the external sign-in round trip leaves in the address of the page it returns to.
 *
 * @module constants/externalSignIn
 */

/** Query parameter carrying the error code of a refused external sign-in or link. */
export const EXTERNAL_ERROR_QUERY = 'externalError'

/** Query parameter carrying the key of a provider that was just linked. */
export const EXTERNAL_LINKED_QUERY = 'externalLinked'

/** Fragment key carrying the pending token when the account needs a second factor. */
export const EXTERNAL_TWO_FACTOR_FRAGMENT_KEY = 'externalTwoFactor'

/** The locale key of the sentence for a code the portal does not know. */
export const EXTERNAL_ERROR_FALLBACK_KEY = 'client.externalLogin.errors.EXTERNAL_SIGN_IN_UNAUTHORIZED'

/** Error codes the external sign-in callback can send back, each with a sentence at `client.externalLogin.errors.<code>`. */
export const EXTERNAL_ERROR_CODES: readonly string[] = [
  'EXTERNAL_SIGN_IN_UNAUTHORIZED',
  'EXTERNAL_SIGN_IN_ACCOUNT_NOT_FOUND',
  'EXTERNAL_LOGIN_ALREADY_LINKED',
  'EXTERNAL_SIGN_IN_REGISTRATION_FAILED',
  'EXTERNAL_SIGN_IN_PROVIDER_NOT_FOUND'
]
