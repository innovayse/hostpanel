/**
 * Tests for DashboardExpiringTrials: a row per trial linking to its service, the total, the empty message and the
 * loading card.
 */
import { describe, expect, it } from 'vitest'
import DashboardExpiringTrials from '@/components/dashboard/DashboardExpiringTrials.vue'
import type { ExpiringTrial } from '@/types/expiringtrial'
import { mountWithApp } from '../../helpers/mount'

/** One trial about to end. */
const trial: ExpiringTrial = {
  serviceId: 7,
  clientId: 3,
  clientName: 'Ada',
  productName: 'Shared Starter',
  domain: null,
  trialEndsAt: '2026-12-06T00:00:00Z',
  trialDaysLeft: 2,
}

describe('DashboardExpiringTrials', () => {
  it('lists the trials with the client, the product, the days left and a link to the service', () => {
    const wrapper = mountWithApp(DashboardExpiringTrials, { props: { trials: [trial], total: 9, loading: false } })

    expect(wrapper.get('[data-testid="dashboard-trial-7"]').attributes('href')).toBe('/clients/3/services/7')
    expect(wrapper.text()).toContain('Ada')
    expect(wrapper.text()).toContain('Shared Starter')
    expect(wrapper.text()).toContain('Days left: 2')
    expect(wrapper.get('[data-testid="dashboard-expiring-trials-total"]').text()).toBe('9')
    expect(wrapper.get('[data-testid="dashboard-expiring-trials-all"]').attributes('href')).toBe('/services?trialStatus=Active')
  })

  it('says no trial ends soon once loaded', () => {
    const wrapper = mountWithApp(DashboardExpiringTrials, { props: { trials: [], total: 0, loading: false } })

    expect(wrapper.text()).toContain('No trials end in the next 7 days.')
    expect(wrapper.find('[data-testid="dashboard-expiring-trials-total"]').exists()).toBe(false)
  })

  it('shows placeholders while the first load runs', () => {
    const wrapper = mountWithApp(DashboardExpiringTrials, { props: { trials: [], total: 0, loading: true } })

    expect(wrapper.attributes('aria-busy')).toBe('true')
    expect(wrapper.findAll('li')).toHaveLength(4)
    expect(wrapper.text()).not.toContain('No trials end')
  })
})
