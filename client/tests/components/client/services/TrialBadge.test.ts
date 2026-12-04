/**
 * Unit tests for TrialBadge: its words in each trial state, and nothing without a trial.
 *
 * @module tests/components/client/services/TrialBadge.test
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import TrialBadge from '~/components/client/services/TrialBadge.vue'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import { TrialStatus } from '~/types/trialstatus'

/**
 * Mounts the badge for a trial.
 *
 * @param trialStatus - Where the trial stands.
 * @param trialDaysLeft - Days left, or null when the trial has no end date.
 * @returns The wrapper.
 */
const badge = (trialStatus: TrialStatus | null, trialDaysLeft: number | null = null) =>
  mountClient(TrialBadge, { props: { service: makeClientService({ trialStatus, trialDaysLeft }) } })

describe('TrialBadge', () => {
  it('shows the days left of a running trial', () => {
    expect(badge(TrialStatus.Active, 5).text()).toBe('client.services.trial.badgeDays')
  })

  it('shows no day count for a trial with no end date', () => {
    expect(badge(TrialStatus.Active).text()).toBe('client.services.trial.badge')
  })

  it('says that payment is awaited', () => {
    expect(badge(TrialStatus.AwaitingPayment).text()).toBe('client.services.trial.awaiting')
  })

  it.each([null, TrialStatus.ConvertedToPaid, TrialStatus.Terminated])('draws nothing for %s', (status) => {
    expect(badge(status).find('[data-testid="service-trial-badge"]').exists()).toBe(false)
  })
})
