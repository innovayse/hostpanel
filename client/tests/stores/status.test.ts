/**
 * Tests for `stores/status.ts`, through the real status API composable and transport against a stub server.
 *
 * The store, not the status page, owns the three reads and the sentence of a failed one, so these assertions pin the
 * contract the page renders from.
 *
 * @module tests/stores/status.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { queryOf, requestsTo, routeTable } from '../helpers/stubRoutes'
import type { StubRouteTable } from '../helpers/stubRoutes'
import type { StubServer } from '../helpers/stubServer'
import { startTransport } from '../helpers/stubTransport'
import { useStatusStore } from '~/stores/status'
import { HttpMethod } from '~/types/httpmethod'
import { StatusUptimeWindow } from '~/types/statuspage'

/** The BFF path of the overview. */
const OVERVIEW = '/api/portal/public/status'

/** The BFF path of the uptime history. */
const UPTIME = '/api/portal/public/status/uptime'

/** The BFF path of the incident history. */
const INCIDENTS = '/api/portal/public/status/incidents'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`; each test fills the ones it needs. */
let table: StubRouteTable

beforeEach(async () => {
  setActivePinia(createPinia())
  table = {}
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

describe('useStatusStore', () => {
  it('keeps the overview it reads', async () => {
    const body = { overallState: 'Operational', groups: [], activeIncidents: [] }
    table[`${HttpMethod.Get} ${OVERVIEW}`] = { body }
    const store = useStatusStore()

    expect(await store.loadOverview()).toEqual(body)
    expect(store.overview).toEqual(body)
    expect(store.overviewError).toBe('')
  })

  it('keeps the sentence and no overview when the read is refused', async () => {
    table[`${HttpMethod.Get} ${OVERVIEW}`] = { status: 422, body: { detail: 'Refused.' } }
    const store = useStatusStore()

    expect(await store.loadOverview()).toBeNull()
    expect(store.overview).toBeNull()
    expect(store.overviewError).toBe('Refused.')
  })

  it('asks for the uptime over the window and leaves it empty on failure', async () => {
    table[`${HttpMethod.Get} ${UPTIME}`] = { body: { days: 30, components: [] } }
    const store = useStatusStore()

    await store.loadUptime(StatusUptimeWindow.Days30)

    expect(queryOf(requestsTo(stub.requests, UPTIME)[0]!).days).toBe(String(StatusUptimeWindow.Days30))
    expect(store.uptime).toEqual({ days: 30, components: [] })

    table[`${HttpMethod.Get} ${UPTIME}`] = { status: 500 }
    await store.loadUptime(StatusUptimeWindow.Days30)

    expect(store.uptime).toBeNull()
  })

  it('keeps the incident history, and the sentence when it is refused', async () => {
    table[`${HttpMethod.Get} ${INCIDENTS}`] = { body: [] }
    const store = useStatusStore()

    expect(await store.loadIncidents(90)).toEqual([])
    expect(queryOf(requestsTo(stub.requests, INCIDENTS)[0]!).days).toBe('90')

    table[`${HttpMethod.Get} ${INCIDENTS}`] = { status: 422, body: { detail: 'Refused.' } }
    expect(await store.loadIncidents(90)).toBeNull()
    expect(store.incidentsError).toBe('Refused.')
  })
})
