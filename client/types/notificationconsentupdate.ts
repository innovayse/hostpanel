/**
 * The body of a consent change.
 *
 * @module types/notificationconsentupdate
 */

import type { NotificationAddressKind } from '~/types/notificationaddresskind'

/** Gives or withdraws consent for one kind of address. */
export interface NotificationConsentUpdate {
  /** The kind of address the change covers. */
  addressKind: NotificationAddressKind
  /** True to give consent, false to withdraw it. */
  granted: boolean
}
