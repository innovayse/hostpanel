/**
 * Tests for ServiceTrialBadge: the days left of a running trial, the awaiting payment pill, and nothing for the rest.
 */
import { describe, expect, it } from 'vitest'
import ServiceTrialBadge from '@/components/services/ServiceTrialBadge.vue'
import { TrialStatus } from '@/types/trialstatus'
import { mountWithApp } from '../../helpers/mount'

/**
 * Mounts the pill.
 *
 * @param status - The trial state.
 * @param daysLeft - Days left.
 * @returns The wrapper.
 */
const badge = (status: TrialStatus | null, daysLeft: number | null) =>
  mountWithApp(ServiceTrialBadge, { props: { status, daysLeft, testid: 'trial' } })

describe('ServiceTrialBadge', () => {
  it('says how many days a running trial has left', () => {
    expect(badge(TrialStatus.Active, 3).text()).toBe('Trial · days left: 3')
  })

  it('says only that it is a trial when no number of days came', () => {
    expect(badge(TrialStatus.Active, null).text()).toBe('Trial')
  })

  it('says an ended trial waits for payment', () => {
    expect(badge(TrialStatus.AwaitingPayment, null).text()).toBe('Trial ended · awaiting payment')
  })

  it.each([null, TrialStatus.ConvertedToPaid, TrialStatus.Terminated])('draws nothing for %s', (status) => {
    expect(badge(status, null).find('[data-testid="trial"]').exists()).toBe(false)
  })
})
