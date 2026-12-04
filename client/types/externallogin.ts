/**
 * One external sign-in linked to the signed-in account.
 */
export interface ExternalLogin {
  /** Key of the provider the login belongs to. */
  providerKey: string
  /** Name of the provider as the person knows it. */
  displayName: string
  /** The address the provider reported, or null when it reported none. */
  email: string | null
  /** When the login was linked, an ISO 8601 instant. */
  linkedAt: string
}
