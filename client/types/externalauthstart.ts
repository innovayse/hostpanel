/**
 * The answer of the start and link calls: where the browser goes to authenticate with the provider.
 */
export interface ExternalAuthStart {
  /** Absolute address of the provider's authorization page. */
  authorizationUrl: string
}
