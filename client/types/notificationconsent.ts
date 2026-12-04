/**
 * One notification consent as the backend reports it.
 *
 * @module types/notificationconsent
 */

import type { NotificationAddressKind } from '~/types/notificationaddresskind'

/** The client's consent for one kind of address. */
export interface NotificationConsent {
  /** The kind of address the consent covers. */
  addressKind: NotificationAddressKind
  /** Whether this deployment sends anything to that kind of address; a kind not offered is not shown. */
  offered: boolean
  /** Whether the client has such an address on file. */
  hasAddress: boolean
  /** Whether consent is currently given. */
  granted: boolean
  /** When consent was last given (ISO 8601); null when it never was. */
  grantedAt: string | null
  /** When consent was last withdrawn (ISO 8601); null when it never was. */
  revokedAt: string | null
  /** When consent was withdrawn because the address changed (ISO 8601); null when the current answer is the client's own. */
  addressChangedAt: string | null
}
