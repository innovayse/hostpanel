import type { ExternalLogin } from '~/types/externallogin'

/**
 * The answer of `GET /api/portal/auth/external-logins`: how the account can sign in.
 */
export interface ExternalLoginList {
  /** Whether the account has a password of its own. */
  hasPassword: boolean
  /** The external logins linked to the account. */
  logins: ExternalLogin[]
}
