/**
 * A running free trial that is about to end, as `GET /api/services/trials/expiring` answers it.
 */

/** One row of the expiring trials list. */
export interface ExpiringTrial {
  /** The service on trial. */
  serviceId: number
  /** The owning client. */
  clientId: number
  /** Full name of the owning client. */
  clientName: string
  /** Name of the ordered product. */
  productName: string
  /** The service's own domain, or null when it has none. */
  domain: string | null
  /** ISO 8601 end of the trial; in the past for one not yet processed. */
  trialEndsAt: string
  /** Whole days left, rounded up; 0 once the end has passed. */
  trialDaysLeft: number
}
