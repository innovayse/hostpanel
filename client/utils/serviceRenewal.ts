/**
 * The one rule that says what the billing date of a service means to the client: the day it renews, the day it ends, or
 * the day it ended. The backend keeps the last renewal date of a service that has ended, so a screen that printed that
 * date as it is would announce a payment nobody will ask for.
 *
 * @module utils/serviceRenewal
 */

import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'

/** What the billing date of a service means. */
export enum ServiceRenewalKind {
  /** The service renews on the date. */
  Renews = 'renews',
  /** The service stops on the date instead of renewing. */
  Ends = 'ends',
  /** The service has ended, on the date. */
  Ended = 'ended',
}

/** The billing date of a service and what it means. */
export interface ServiceRenewal {
  /** What the date means. */
  kind: ServiceRenewalKind
  /** The date (ISO 8601); null when it is not known. */
  date: string | null
}

/**
 * Reads what comes next for a service: a renewal, its end, or nothing because it has ended.
 *
 * @param service - The service as the client area reads it.
 * @returns The date to show and what it means.
 */
export const serviceRenewal = (
  service: Pick<ClientService, 'status' | 'nextRenewalAt' | 'endsAtPeriodEnd' | 'endsAt' | 'terminatedAt'>,
): ServiceRenewal => {
  if (service.status === ServiceStatus.Terminated) {
    return { kind: ServiceRenewalKind.Ended, date: service.terminatedAt ?? null }
  }
  if (service.endsAtPeriodEnd) {
    return { kind: ServiceRenewalKind.Ends, date: service.endsAt ?? service.nextRenewalAt ?? null }
  }
  return { kind: ServiceRenewalKind.Renews, date: service.nextRenewalAt ?? null }
}
