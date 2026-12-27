/**
 * Unit tests for serviceRenewal: what the billing date of a service means while it runs, once it is set to end and after
 * it has ended.
 */
import { describe, expect, it } from 'vitest'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import { ServiceStatus } from '~/types/servicestatus'
import { ServiceRenewalKind, serviceRenewal } from '~/utils/serviceRenewal'

/** The next due date of the sample service. */
const NEXT = '2027-01-15T00:00:00Z'

/** The end of the period a cancelled service runs to. */
const END = '2027-01-10T00:00:00Z'

/** The day the ended service was terminated. */
const PAST = '2026-12-26T00:00:00Z'

describe('serviceRenewal', () => {
  it('names the renewal of a running service', () => {
    expect(serviceRenewal(makeClientService({ nextRenewalAt: NEXT }))).toEqual({ kind: ServiceRenewalKind.Renews, date: NEXT })
  })

  it('names the end of a service that will not renew', () => {
    expect(serviceRenewal(makeClientService({ nextRenewalAt: NEXT, endsAtPeriodEnd: true, endsAt: END }))).toEqual({ kind: ServiceRenewalKind.Ends, date: END })
    expect(serviceRenewal(makeClientService({ nextRenewalAt: NEXT, endsAtPeriodEnd: true, endsAt: null }))).toEqual({ kind: ServiceRenewalKind.Ends, date: NEXT })
  })

  it('names the day a service ended and never its old renewal date', () => {
    expect(serviceRenewal(makeClientService({ status: ServiceStatus.Terminated, nextRenewalAt: NEXT, endsAtPeriodEnd: true, terminatedAt: PAST })))
      .toEqual({ kind: ServiceRenewalKind.Ended, date: PAST })
    expect(serviceRenewal(makeClientService({ status: ServiceStatus.Terminated, nextRenewalAt: NEXT })))
      .toEqual({ kind: ServiceRenewalKind.Ended, date: null })
  })
})
