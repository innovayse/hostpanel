/**
 * What the backend answers a completed external sign-in or link round trip with.
 */
export interface ExternalCallbackResult {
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
