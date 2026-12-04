/**
 * An identity provider the operator offers for signing in, as `GET /api/portal/auth/external/providers`
 * lists it. The portal knows nothing about a provider beyond what is here.
 */
export interface ExternalProvider {
  /** Stable key that names the provider in the start and link calls. */
  providerKey: string
  /** Name shown on the button. */
  displayName: string
  /** Relative URL of the provider's icon, or null when it has none. */
  iconUrl: string | null
}
