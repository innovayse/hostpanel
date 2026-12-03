/**
 * Tests for the accounting events API composable: paths, verbs and query strings through the real `useApi`
 * transport with `fetch` stubbed.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { useAccountingEventsApi } from '@/composables/apis/useAccountingEventsApi'
import { callOf, json, stubFetch } from '../../helpers/fetch'

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('useAccountingEventsApi', () => {
  it('listFailed sends the page, the size and the plugin search', async () => {
    const mock = stubFetch(json({ items: [], totalCount: 0 }))

    await useAccountingEventsApi().listFailed('xero', 2, 25)
    expect(callOf(mock)).toMatchObject({
      url: '/api/billing/accounting-events/failed?page=2&pageSize=25&search=xero',
      method: 'GET',
    })
  })

  it('listFailed leaves the search out when there is none', async () => {
    const mock = stubFetch(json({ items: [], totalCount: 0 }))

    await useAccountingEventsApi().listFailed(undefined, 1, 10)
    expect(callOf(mock).url).toBe('/api/billing/accounting-events/failed?page=1&pageSize=10')
  })

  it('retry POSTs to the event', async () => {
    const mock = stubFetch(new Response(null, { status: 204 }))

    await useAccountingEventsApi().retry(7)
    expect(callOf(mock)).toMatchObject({ url: '/api/billing/accounting-events/7/retry', method: 'POST' })
  })
})
