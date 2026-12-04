/**
 * Tests for `utils/serviceTrial.ts`: which trials are shown and which may be ended early.
 *
 * @module tests/utils/serviceTrial.test
 */
import { describe, expect, it } from 'vitest'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import { ServiceStatus } from '~/types/servicestatus'
import { TrialStatus } from '~/types/trialstatus'
import { canUpgradeTrial, isTrialShown } from '~/utils/serviceTrial'

describe('isTrialShown', () => {
  it.each([
    [TrialStatus.Active, true],
    [TrialStatus.AwaitingPayment, true],
    [TrialStatus.ConvertedToPaid, false],
    [TrialStatus.Terminated, false],
    [null, false]
  ])('for %s is %s', (trialStatus, shown) => {
    expect(isTrialShown(makeClientService({ trialStatus }))).toBe(shown)
  })
})

describe('canUpgradeTrial', () => {
  it.each([
    ['a running trial on a set-up service', TrialStatus.Active, ServiceStatus.Active, true],
    ['a running trial on a service not set up yet', TrialStatus.Active, ServiceStatus.Pending, false],
    ['a trial waiting for payment', TrialStatus.AwaitingPayment, ServiceStatus.Active, false],
    ['a service without a trial', null, ServiceStatus.Active, false]
  ])('for %s is %s', (_label, trialStatus, status, allowed) => {
    expect(canUpgradeTrial(makeClientService({ trialStatus, status }))).toBe(allowed)
  })
})
