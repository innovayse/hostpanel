/**
 * Tests for `composables/apis/useStatusApi.ts`.
 *
 * Each endpoint function is called for real through `apiFetch` against a stub server, and the test asserts on the
 * path, verb and query that arrived.
 *
 * @module tests/composables/apis/useStatusApi.test
 */

import { afterEach, describe, it } from 'vitest'
import { expectLastRequest, startTransport } from '../../helpers/stubTransport'
import type { ExpectedRequest } from '../../helpers/stubTransport'
import type { StubServer } from '../../helpers/stubServer'
import { useStatusApi } from '~/composables/apis/useStatusApi'
import { HttpMethod } from '~/types/httpmethod'
import { StatusUptimeWindow } from '~/types/statuspage'

/** The stub started by the current test. */
let stub: StubServer | undefined

afterEach(async () => {
  await stub?.close()
  stub = undefined
})

/** The api surface under test. */
const api = useStatusApi()

/** Every endpoint function with the request it must send. */
const rows: ExpectedRequest[] = [
  { name: 'fetchOverview reads the overview', call: () => api.fetchOverview(), method: HttpMethod.Get, url: '/api/portal/public/status' },
  { name: 'fetchUptime reads the uptime over the window', call: () => api.fetchUptime(StatusUptimeWindow.Days60), method: HttpMethod.Get, url: '/api/portal/public/status/uptime?days=60' },
  { name: 'fetchIncidents reads the incidents of the last days', call: () => api.fetchIncidents(90), method: HttpMethod.Get, url: '/api/portal/public/status/incidents?days=90' },
]

describe('useStatusApi', () => {
  it.each(rows)('$name', async (row) => {
    stub = await startTransport()

    await row.call()

    expectLastRequest(stub, row)
  })
})
