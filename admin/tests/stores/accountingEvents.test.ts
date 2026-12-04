/**
 * Tests for the accounting events store: a load fills the page and the total, a refusal lands in `error` as the API
 * sentence while the earlier page stays, and a retry reports whether it was accepted and keeps its refusal in
 * `retryError`, apart from the list.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useAccountingEventsStore } from '@/stores/accountingEvents'
import { AccountingEventErrorCode, AccountingEventKind } from '@/types/accountingevent'
import type { FailedAccountingEvent } from '@/types/accountingevent'
import { callOf, json, problem, stubFetch } from '../helpers/fetch'

/** One failed delivery as the list endpoint returns it. */
const failed: FailedAccountingEvent = {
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
}

beforeEach(() => {
  setActivePinia(createPinia())
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('accountingEventsStore', () => {
  it('fetchPage fills the events and the total, trims the search and clears loading', async () => {
    const mock = stubFetch(json({ items: [failed], pageNumber: 1, pageSize: 20, totalCount: 7, totalPages: 1 }))
    const store = useAccountingEventsStore()

    await store.fetchPage(1, ' xero ')

    expect(store.events).toEqual([failed])
    expect(store.totalCount).toBe(7)
    expect(store.loading).toBe(false)
    expect(store.error).toBeNull()
    expect(callOf(mock).url).toContain('/api/billing/accounting-events/failed?page=1')
    expect(callOf(mock).url).toContain('search=xero')
  })

  it('fetchPage shows the API sentence on refusal and keeps the earlier page', async () => {
    const store = useAccountingEventsStore()
    stubFetch(json({ items: [failed], pageNumber: 1, pageSize: 20, totalCount: 1, totalPages: 1 }))
    await store.fetchPage(1)

    stubFetch(problem('Not allowed.', 403))
    await store.fetchPage(1)

    expect(store.error).toBe('Not allowed.')
    expect(store.events).toEqual([failed])
    expect(store.loading).toBe(false)
  })

  it('retry reports an accepted request and posts to the event', async () => {
    const mock = stubFetch(new Response(null, { status: 204 }))
    const store = useAccountingEventsStore()

    expect(await store.retry(4)).toBe(true)
    expect(callOf(mock)).toMatchObject({ url: '/api/billing/accounting-events/4/retry', method: 'POST' })
    expect(store.retryError).toBeNull()
  })

  it('retry keeps a refusal in retryError and leaves the list error alone', async () => {
    stubFetch(problem('The event is no longer retryable.', 409))
    const store = useAccountingEventsStore()

    expect(await store.retry(4)).toBe(false)
    expect(store.retryError).toBe('The event is no longer retryable.')
    expect(store.error).toBeNull()
  })
})
