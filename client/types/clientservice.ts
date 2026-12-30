/**
 * One hosting service the client owns, exactly as the backend's `ClientServiceDto` sends it
 * (camelCase wire). `GET /api/portal/client/services` returns a list of these and
 * `GET /api/portal/client/services/{id}` returns one.
 *
 * @module types/clientservice
 */

import type { BillingCycle } from '~/types/billingcycle'
import type { ProductType } from '~/types/producttype'
import type { ServiceServer } from '~/types/serviceserver'
import type { ServiceStatus } from '~/types/servicestatus'
import type { ServiceUsage } from '~/types/serviceusage'
import type { SuspensionSource } from '~/types/suspensionsource'
import type { TrialStatus } from '~/types/trialstatus'

/** One hosting service the client owns. */
export interface ClientService {
  /** Service primary key. */
  id: number
  /** Id of the product the service was ordered from. */
  productId: number
  /** Name of the ordered product; every service has one, since its product cannot be deleted. */
  productName: string
  /** SKU of the ordered product; null when the product has none. */
  sku: string | null
  /** True when the product is a digital one, delivered by a fulfilment plugin: there is nothing to set up on a server. */
  isDigital: boolean
  /** True when the service is one purchase that never renews; its price is what was paid. */
  isOneTime?: boolean
  /** True when the service is one of a plugin's offers rather than hosting: only its billing is shown. */
  isPluginOffer?: boolean
  /** Billing cycle the service renews on. */
  billingCycle: BillingCycle
  /** Current lifecycle status. */
  status: ServiceStatus
  /** Next renewal date (ISO 8601); null while the service is not active yet. */
  nextRenewalAt: string | null
  /** Domain the service is attached to; null when none. */
  domain: string | null
  /** Control-panel username; null until the service is set up. */
  username: string | null
  /** Amount charged each cycle. */
  price: number
  /** Amount charged on the first invoice. */
  firstPaymentAmount: number
  /** Payment method used; null when not set. */
  paymentMethod: string | null
  /** The assigned server; null when none is assigned. */
  server: ServiceServer | null
  /** When the service was ordered (ISO 8601), shown as its registration date. */
  createdAt: string
  /** Why the service is suspended; null when it is not suspended. */
  suspensionSource: SuspensionSource | null
  /** The disk and bandwidth figures the server last reported; null when it reported none. */
  usage: ServiceUsage | null
  /**
   * The IP address or host name a licence service is bound to, available while the licence is still
   * being issued; null for every service that is not a licence.
   */
  licenceBinding: string | null
  /** Whether the client may reinstall the service's account: its product allows it and the service is active. */
  mayReinstall?: boolean
  /** The type of the ordered product; an `Ssl` service is a certificate and is the only kind with a certificate panel. */
  productType: ProductType
  /**
   * Id of the location the service's virtual server is created in, as the platform lists it; null (or absent) for none or
   * the platform's default. Shown by the name the product's location list gives it, else the id.
   */
  locationId?: string | null
  /** Where the service's free trial stands; null (or absent) for a service that never was a trial. */
  trialStatus?: TrialStatus | null
  /** When the free trial ends (ISO 8601); null for none, and for a hosting trial that is not set up yet. */
  trialEndsAt?: string | null
  /** Whole days left of a running trial, rounded up; null when no trial runs or it has no end date yet. */
  trialDaysLeft?: number | null
  /** Whether the service ends at the end of its paid period instead of renewing (set to terminate at cycle end, or a cancellation is open). */
  endsAtPeriodEnd?: boolean
  /** When the service ends (ISO 8601) while `endsAtPeriodEnd` holds; null otherwise. */
  endsAt?: string | null
  /** When the service ended (ISO 8601); null while it has not. `nextRenewalAt` keeps the last date of an ended service. */
  terminatedAt?: string | null
}
