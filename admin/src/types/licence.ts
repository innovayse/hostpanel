/**
 * Types of the Licence product type: the vendor products a licence reseller account sells, and the licence a service holds.
 *
 * The licence key itself is never part of these types: the API never returns it.
 */

/** What a licence is bound to at the vendor. */
export enum LicenceBindingKind {
  /** The licence is bound to an IP address. */
  IpAddress = 'IpAddress',
  /** The licence is bound to a hostname. */
  Hostname = 'Hostname',
}

/** The state of a licence at the vendor, as read live. */
export enum LicenceStatus {
  /** The licence is issued and valid. */
  Active = 'Active',
  /** The licence is not issued yet. */
  Pending = 'Pending',
  /** The licence is suspended. */
  Suspended = 'Suspended',
  /** The licence ran out. */
  Expired = 'Expired',
  /** The licence was cancelled. */
  Cancelled = 'Cancelled',
}

/** The codes of refusals the licence screens map to their own sentence. */
export enum LicenceErrorCode {
  /** The address given is not a valid binding for the licence product. */
  BindingInvalid = 'LICENCE_BINDING_INVALID',
  /** The service is not a licence service. */
  ServiceNotLicence = 'SERVICE_NOT_LICENCE',
  /** The server's module is not a licence plugin. */
  ServerNotLicence = 'SERVER_NOT_LICENCE',
  /** The licence product names no vendor product. */
  ProductMissing = 'LICENCE_PRODUCT_MISSING',
  /** The address is not valid for the vendor. */
  PanelAddressInvalid = 'PANEL_ADDRESS_INVALID',
  /** The address is already used by another licence. */
  PanelAddressTaken = 'PANEL_ADDRESS_TAKEN',
  /** The vendor could not be reached or refused the read. */
  UpstreamFailed = 'SERVICE_LICENCE_UPSTREAM_FAILED',
}

/** A product the vendor sells through a licence reseller account (`GET /admin/servers/{id}/licence/products`). */
export interface LicenceProductDto {
  /** The vendor's product id. */
  id: string
  /** The product's name. */
  name: string
  /** What the product can be bound to. */
  bindings: LicenceBindingKind[]
}

/** The licence a service holds, read live from the vendor (`GET /provisioning/{id}/licence`). */
export interface LicenceInfoDto {
  /** The vendor's product id. */
  productId: string
  /** The address the licence is bound to. */
  binding: string
  /** Whether the binding is an IP address or a hostname. */
  bindingKind: LicenceBindingKind
  /** The state of the licence at the vendor. */
  status: LicenceStatus
  /** ISO 8601 expiry, or null when the licence does not expire. */
  expiresAt: string | null
}

/** Body of the rebind request (`POST /provisioning/{id}/licence/rebind`). */
export interface LicenceRebindPayload {
  /** The new address. */
  binding: string
}
