/**
 * Tests for `stores/portalSummary.ts`, through the real API composable and transport against a stub server.
 *
 * The layout's bell and side-menu badges render from this store, so these pin that it reads the counts once per call,
 * shares an overlapping read, keeps the last counts after a failure and only refreshes once the layout has read them.
 *
 * @module tests/stores/portalSummary.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { startTransport } from '../helpers/stubTransport'
import { readOf, requestsTo, routeTable } from '../helpers/stubRoutes'
import type { StubRouteTable } from '../helpers/stubRoutes'
import type { StubServer } from '../helpers/stubServer'
import { markCustomerKnown } from '~/tests/helpers/knownCustomer'
import { usePortalSummaryStore } from '~/stores/portalSummary'
import type { PortalSummary } from '~/stores/portalSummary'

/** Where the store reads the counts. */
const SUMMARY_PATH = '/api/portal/client/summary'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test, by `METHOD /path`. */
let table: StubRouteTable

/** Counts as the API answers them, with tickets hidden by the person's permissions. */
const COUNTS: PortalSummary = {
  unpaidInvoices: 2,
  services: 3,
  servicesAwaitingSetup: 1,
  domains: 4,
  domainsExpiringSoon: 1,
  openTickets: null
}

beforeEach(async () => {
  setActivePinia(createPinia())
  markCustomerKnown()
  table = {}
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

describe('usePortalSummaryStore.load', () => {
  it('reads the counts and marks them loaded', async () => {
    table[readOf(SUMMARY_PATH)] = { body: COUNTS }
    const store = usePortalSummaryStore()

    await store.load()

    expect(store.summary).toEqual(COUNTS)
    expect(store.loaded).toBe(true)
    expect(store.error).toBe('')
  })

  it('sends one request for overlapping callers', async () => {
    table[readOf(SUMMARY_PATH)] = { body: COUNTS }
    const store = usePortalSummaryStore()

    await Promise.all([store.load(), store.load()])

    expect(requestsTo(stub.requests, SUMMARY_PATH)).toHaveLength(1)
  })

  it('keeps the last counts and reports the failure when a read fails', async () => {
    table[readOf(SUMMARY_PATH)] = { body: COUNTS }
    const store = usePortalSummaryStore()
    await store.load()

    table[readOf(SUMMARY_PATH)] = { status: 500, body: { detail: 'Down.' } }
    const result = await store.load()

    expect(result).toBeNull()
    expect(store.summary).toEqual(COUNTS)
    expect(store.error).not.toBe('')
    expect(store.loaded).toBe(false)
  })
})

describe('usePortalSummaryStore.refresh', () => {
  it('sends nothing before the layout has read the counts', async () => {
    const store = usePortalSummaryStore()

    await store.refresh()

    expect(requestsTo(stub.requests, SUMMARY_PATH)).toHaveLength(0)
  })

  it('reads the counts again once they were read', async () => {
    table[readOf(SUMMARY_PATH)] = { body: COUNTS }
    const store = usePortalSummaryStore()
    await store.load()

    table[readOf(SUMMARY_PATH)] = { body: { ...COUNTS, unpaidInvoices: 0 } }
    await store.refresh()

    expect(requestsTo(stub.requests, SUMMARY_PATH)).toHaveLength(2)
    expect(store.summary?.unpaidInvoices).toBe(0)
  })
})
