/**
 * Mount tests for InvoicePendingRefunds: nothing without refunds, the row with amount, status and times,
 * the claim link only for an https address (opened safely in a new tab), Check now only on a pending refund
 * of an editable invoice, and a check that posts, reloads the invoice and reports the outcome (the API's own
 * sentence on a refusal, a rate-limit refusal included).
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import InvoicePendingRefunds from '@/components/billing/InvoicePendingRefunds.vue'
import { PendingGatewayRefundStatus } from '@/types/invoice'
import type { PendingGatewayRefund } from '@/types/invoice'
import { invoiceFixture } from '../../helpers/billingFixtures'
import { json, problem } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { stubRoutes } from '../../helpers/routes'
import { toastMessages } from '../../helpers/toasts'

afterEach(() => {
  vi.unstubAllGlobals()
})

/**
 * Builds a pending refund as the API sends it.
 *
 * @param overrides - Fields to replace.
 * @returns The refund.
 */
const refundFixture = (overrides: Partial<PendingGatewayRefund> = {}): PendingGatewayRefund => ({
  id: 5,
  amount: 12.5,
  currency: 'USD',
  status: PendingGatewayRefundStatus.Pending,
  createdAt: '2026-10-20T08:00:00Z',
  checkedAt: null,
  resolvedAt: null,
  claimUrl: 'https://pay.example.com/claim/abc',
  attentionReason: null,
  ...overrides,
})

/**
 * Mounts the list for an invoice that carries the given refunds.
 *
 * @param refunds - The refunds of the invoice.
 * @param props - Extra props.
 * @returns The wrapper.
 */
const mountList = (refunds: PendingGatewayRefund[], props: Record<string, unknown> = {}) =>
  mountWithApp(InvoicePendingRefunds, { props: { invoice: invoiceFixture({ pendingRefunds: refunds }), ...props } })

describe('InvoicePendingRefunds', () => {
  it('renders nothing when the invoice has no pending refunds', () => {
    const wrapper = mountList([])

    expect(wrapper.find('[data-testid="billing-invoice-pending-refunds"]').exists()).toBe(false)
  })

  it('lists the amount, the status and the times of a refund', () => {
    const wrapper = mountList([refundFixture({ checkedAt: '2026-10-21T09:30:00Z' })])

    const row = wrapper.get('[data-testid="billing-invoice-pending-refund-5"]').text()
    expect(row).toContain('12.50 USD')
    expect(row).toContain('Pending')
    expect(row).toContain('20/10/2026')
    expect(row).toContain('21/10/2026')
  })

  it('opens an https claim link in a new tab without leaking the opener', () => {
    const wrapper = mountList([refundFixture()])

    const link = wrapper.get('[data-testid="billing-invoice-pending-refund-claim-5"]')
    expect(link.attributes('href')).toBe('https://pay.example.com/claim/abc')
    expect(link.attributes('target')).toBe('_blank')
    expect(link.attributes('rel')).toBe('noopener noreferrer')
  })

  it('shows no link for a claim address that is not https', () => {
    const insecure = mountList([refundFixture({ claimUrl: 'http://pay.example.com/claim/abc' })])
    const script = mountList([refundFixture({ claimUrl: 'javascript:alert(1)' })])
    const none = mountList([refundFixture({ claimUrl: null })])

    for (const wrapper of [insecure, script, none]) {
      expect(wrapper.find('[data-testid="billing-invoice-pending-refund-claim-5"]').exists()).toBe(false)
    }
  })

  it('shows the attention reason as plain text only on a refund that needs attention', () => {
    const reason = '<b>Invoice</b> refused the refund'
    const attention = mountList([refundFixture({ status: PendingGatewayRefundStatus.NeedsAttention, attentionReason: reason })])
    const pending = mountList([refundFixture({ attentionReason: reason })])

    const line = attention.get('[data-testid="billing-invoice-pending-refund-reason-5"]')
    expect(line.text()).toBe(reason)
    expect(line.find('b').exists()).toBe(false)
    expect(pending.find('[data-testid="billing-invoice-pending-refund-reason-5"]').exists()).toBe(false)
  })

  it('offers Check now only on a pending refund of an editable invoice', () => {
    const pending = mountList([refundFixture()])
    const done = mountList([refundFixture({ status: PendingGatewayRefundStatus.Completed, resolvedAt: '2026-10-22T08:00:00Z' })])
    const readonly = mountList([refundFixture()], { readonly: true })

    expect(pending.find('[data-testid="billing-invoice-pending-refund-check-5"]').exists()).toBe(true)
    expect(done.find('[data-testid="billing-invoice-pending-refund-check-5"]').exists()).toBe(false)
    expect(readonly.find('[data-testid="billing-invoice-pending-refund-check-5"]').exists()).toBe(false)
  })

  it('posts the check, reloads the invoice and reports it', async () => {
    const mock = stubRoutes({
      'POST /api/billing/1/pending-refunds/5/check': () => json(refundFixture({ status: PendingGatewayRefundStatus.Completed })),
      'GET /api/billing/1': () => json(invoiceFixture()),
    })
    const wrapper = mountList([refundFixture()])

    await wrapper.get('[data-testid="billing-invoice-pending-refund-check-5"]').trigger('click')
    await flushPromises()

    expect(mock.mock.calls.some(([url, init]) =>
      String(url).endsWith('/billing/1/pending-refunds/5/check') && (init as RequestInit).method === 'POST')).toBe(true)
    expect(mock.mock.calls.some(([url]) => String(url).endsWith('/billing/1'))).toBe(true)
    expect(toastMessages().join(' ')).toContain('Refund checked.')
  })

  it('reports the API sentence when the check is refused, a rate limit included', async () => {
    stubRoutes({
      'POST /api/billing/1/pending-refunds/5/check': () => problem('Too many requests. Try again shortly.', 429),
    })
    const wrapper = mountList([refundFixture()])

    await wrapper.get('[data-testid="billing-invoice-pending-refund-check-5"]').trigger('click')
    await flushPromises()

    expect(toastMessages().join(' ')).toContain('Too many requests.')
  })
})
