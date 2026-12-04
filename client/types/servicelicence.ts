/**
 * The licence of a licence service, as `GET /api/me/services/{id}/licence` answers it. The licence key
 * itself is never part of the answer: the backend does not return it, and nothing here asks for it.
 *
 * @module types/servicelicence
 */

/** What kind of address a licence is bound to. */
export enum LicenceBindingKind {
  /** A public IPv4 or IPv6 address. */
  IpAddress = 'IpAddress',
  /** A host name with at least two labels. */
  Hostname = 'Hostname'
}

/** The state of a licence. */
export enum LicenceStatus {
  /** Issued and valid. */
  Active = 'Active',
  /** Ordered, not issued yet. */
  Pending = 'Pending',
  /** Switched off. */
  Suspended = 'Suspended',
  /** Past its end date. */
  Expired = 'Expired',
  /** Cancelled. */
  Cancelled = 'Cancelled'
}

/** The licence of one service. */
export interface ServiceLicence {
  /** The provider's id of the licensed product. */
  productId: string
  /** The IP address or host name the licence is bound to. */
  binding: string
  /** Whether {@link binding} is an address or a host name. */
  bindingKind: LicenceBindingKind
  /** The state of the licence. */
  status: LicenceStatus
  /** When the licence ends (ISO 8601); null when it does not end. */
  expiresAt: string | null
}
