/**
 * Tests for AccountingFailuresView: it asks the API for the failed deliveries and renders each row with its plugin, event,
 * document link and last error, draws the schema's columns, shows the empty state and a refused load with its Retry, and
 * retries a delivery only after the confirmation, toasting the outcome and loading the list again.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import AccountingFailuresView from '@/views/AccountingFailuresView.vue'
import schema from '@/views/AccountingFailuresView.schema'
import { AccountingEventErrorCode, AccountingEventKind } from '@/types/accountingevent'
import type { FailedAccountingEvent } from '@/types/accountingevent'
import { callOf, json, problem, stubFetch } from '../helpers/fetch'
import { mountRouted } from '../helpers/mount'
import { renderedCaptions, schemaCaptions } from '../helpers/schemaTable'
import { stubRoutes } from '../helpers/routes'
import { toastMessages } from '../helpers/toasts'

/** The address the view is mounted at. */
const PATH = '/billing/accounting-failures'

/**
 * Builds a failed delivery as the API sends it.
 *
 * @param overrides - Fields to replace.
 * @returns The event.
 */
const eventFixture = (overrides: Partial<FailedAccountingEvent> = {}): FailedAccountingEvent => ({
  id: 4,
  pluginId: 'xero',
  kind: AccountingEventKind.InvoicePaid,
  invoiceId: 5,
  creditNoteId: null,
  transactionId: null,
  documentDeleted: false,
  attempts: 3,
  lastErrorCode: AccountingEventErrorCode.PluginFailed,
  createdAt: '2026-10-14T09:00:00Z',
  ...overrides,
})

/**
 * A page of the list.
 *
 * @param items - The events on the page.
 * @returns The response body.
 */
const pageOf = (items: FailedAccountingEvent[]) => ({ items, pageNumber: 1, pageSize: 20, totalCount: items.length, totalPages: 1 })

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('AccountingFailuresView', () => {
  it('asks for the failed deliveries and renders each row', async () => {
    setActivePinia(createPinia())
    const mock = stubFetch(json(pageOf([eventFixture()])))
    const { wrapper } = await mountRouted(AccountingFailuresView, PATH, PATH)
    await flushPromises()

    expect(callOf(mock).url).toContain('/api/billing/accounting-events/failed?page=1')
    const table = wrapper.get('[data-testid="billing-accounting-failures-table"]').text()
    expect(table).toContain('xero')
    expect(table).toContain('Invoice paid')
    expect(table).toContain('The accounting plugin reported an error.')
    expect(table).toContain('14/10/2026')
    expect(wrapper.get('[data-testid="billing-accounting-failures-invoice-4"]').attributes('href')).toBe('/billing/5')
  })

  it('names a deleted document without a link, and a credit note by its own link', async () => {
    setActivePinia(createPinia())
    stubFetch(json(pageOf([
      eventFixture({ id: 1, documentDeleted: true }),
      eventFixture({ id: 2, invoiceId: null, creditNoteId: 8 }),
    ])))
    const { wrapper } = await mountRouted(AccountingFailuresView, PATH, PATH)
    await flushPromises()

    expect(wrapper.find('[data-testid="billing-accounting-failures-invoice-1"]').exists()).toBe(false)
    expect(wrapper.text()).toContain('#5 (deleted)')
    expect(wrapper.find('[data-testid="billing-accounting-failures-credit-note-2"]').exists()).toBe(true)
  })

  it('draws the headers of the schema columns, in order', async () => {
    setActivePinia(createPinia())
    stubFetch(json(pageOf([eventFixture()])))
    const { wrapper } = await mountRouted(AccountingFailuresView, PATH, PATH)
    await flushPromises()

    expect(renderedCaptions(wrapper)).toEqual(schemaCaptions(schema.table.columns))
  })

  it('shows the empty state when nothing failed', async () => {
    setActivePinia(createPinia())
    stubFetch(json(pageOf([])))
    const { wrapper } = await mountRouted(AccountingFailuresView, PATH, PATH)
    await flushPromises()

    expect(wrapper.get('[data-testid="billing-accounting-failures-table"]').text()).toContain('No failed accounting deliveries.')
  })

  it('shows the sentence of a refused load and loads again from its Retry', async () => {
    setActivePinia(createPinia())
    stubFetch(problem('Not allowed.', 403))
    const { wrapper } = await mountRouted(AccountingFailuresView, PATH, PATH)
    await flushPromises()
    expect(wrapper.get('[data-testid="billing-accounting-failures-error"]').text()).toContain('Not allowed.')
    const before = vi.mocked(fetch).mock.calls.length

    await wrapper.get('[data-testid="billing-accounting-failures-error-retry"]').trigger('click')
    await flushPromises()

    expect(vi.mocked(fetch).mock.calls.length).toBeGreaterThan(before)
  })

  it('retries a delivery only after the confirmation, then toasts and reloads', async () => {
    setActivePinia(createPinia())
    const mock = stubRoutes({
      'GET /api/billing/accounting-events/failed': () => json(pageOf([eventFixture()])),
      'POST /api/billing/accounting-events/4/retry': () => new Response(null, { status: 204 }),
    })
    const { wrapper } = await mountRouted(AccountingFailuresView, PATH, PATH)
    await flushPromises()

    await wrapper.get('[data-testid="billing-accounting-failures-retry-4"]').trigger('click')
    expect(mock.mock.calls.some(([url]) => String(url).endsWith('/retry'))).toBe(false)

    await wrapper.get('[data-testid="dialog-confirm"]').trigger('click')
    await flushPromises()

    expect(mock.mock.calls.some(([url, init]) => String(url).endsWith('/4/retry') && (init as RequestInit).method === 'POST')).toBe(true)
    expect(mock.mock.calls.filter(([url]) => String(url).includes('/failed')).length).toBe(2)
    expect(toastMessages().join(' ')).toContain('Retry requested.')
  })

  it('toasts the API sentence of a refused retry', async () => {
    setActivePinia(createPinia())
    stubRoutes({
      'GET /api/billing/accounting-events/failed': () => json(pageOf([eventFixture()])),
      'POST /api/billing/accounting-events/4/retry': () => problem('The event is no longer retryable.', 409),
    })
    const { wrapper } = await mountRouted(AccountingFailuresView, PATH, PATH)
    await flushPromises()

    await wrapper.get('[data-testid="billing-accounting-failures-retry-4"]').trigger('click')
    await wrapper.get('[data-testid="dialog-confirm"]').trigger('click')
    await flushPromises()

    expect(toastMessages().join(' ')).toContain('The event is no longer retryable.')
  })
})
