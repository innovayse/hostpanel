/**
 * Unit tests for PendingRefundCard: the refunds still waiting for the gateway, each with its amount and start date,
 * and a claim button that exists only for an `https://` link.
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import PendingRefundCard from '~/components/client/invoices/PendingRefundCard.vue'
import { ClientPendingRefundStatus } from '~/types/clientpendingrefund'
import type { ClientPendingRefund } from '~/types/clientpendingrefund'

/**
 * Builds a pending refund.
 *
 * @param overrides - Members that differ from a 10 USD refund with an https claim link.
 * @returns The refund.
 */
const refund = (overrides: Partial<ClientPendingRefund> = {}): ClientPendingRefund => ({
  amount: 10,
  currency: 'USD',
  status: ClientPendingRefundStatus.Pending,
  createdAt: '2026-12-01T10:00:00Z',
  claimUrl: 'https://gateway.example/claim/1',
  ...overrides
})

describe('PendingRefundCard', () => {
  it('shows the heading and the pending status', () => {
    const wrapper = mountClient(PendingRefundCard, { props: { refunds: [refund()] } })

    expect(wrapper.text()).toContain('client.invoices.pendingRefund.heading')
    expect(wrapper.find('[data-testid="pending-refund-status"]').text()).toBe('client.invoices.pendingRefund.status')
  })

  it('lists one row per refund with its amount in the refund currency', () => {
    const wrapper = mountClient(PendingRefundCard, { props: { refunds: [refund(), refund({ amount: 5, currency: 'EUR', claimUrl: null })] } })

    const rows = wrapper.findAll('[data-testid="pending-refund-row"]')
    expect(rows).toHaveLength(2)
    expect(rows[0]?.find('[data-testid="pending-refund-amount"]').text()).toContain('$10.00')
    expect(rows[1]?.find('[data-testid="pending-refund-amount"]').text()).toContain('5.00')
  })

  it('offers a claim link that opens in a new tab for an https address', () => {
    const wrapper = mountClient(PendingRefundCard, { props: { refunds: [refund()] } })

    const claim = wrapper.find('[data-testid="pending-refund-claim"]')
    expect(claim.attributes('href')).toBe('https://gateway.example/claim/1')
    expect(claim.attributes('target')).toBe('_blank')
    expect(claim.attributes('rel')).toBe('noopener noreferrer')
  })

  it('accepts the scheme in any letter case', () => {
    const wrapper = mountClient(PendingRefundCard, { props: { refunds: [refund({ claimUrl: 'HTTPS://gateway.example/claim/1' })] } })

    expect(wrapper.find('[data-testid="pending-refund-claim"]').exists()).toBe(true)
  })

  it.each([
    ['no link', null],
    ['an http link', 'http://gateway.example/claim/1'],
    ['a script link', 'javascript:alert(1)'],
    ['a relative link', '/claim/1']
  ])('offers no claim link for %s', (_name, claimUrl) => {
    const wrapper = mountClient(PendingRefundCard, { props: { refunds: [refund({ claimUrl })] } })

    expect(wrapper.find('[data-testid="pending-refund-claim"]').exists()).toBe(false)
  })
})
