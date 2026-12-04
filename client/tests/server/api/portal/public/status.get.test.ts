/**
 * Tests for `GET /api/portal/public/status`: it reads the anonymous status overview and passes it through.
 *
 * @module tests/server/api/portal/public/status.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend } from '../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../helpers/bffHarness'
import type { StubServer } from '../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/public/status.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/public/status', () => {
  it('reads the overview, forwarding the reader language, and passes it through as sent', async () => {
    const overview = { overallState: 'Operational', groups: [], activeIncidents: [] }
    backend.respondWith(() => ({ body: overview }))

    const result = await route.default(makeEvent({ headers: { 'x-language': 'hy' } }))

    expect(backend.requests[0]?.url).toBe('/api/public/status')
    expect(backend.requests[0]?.headers['x-language']).toBe('hy')
    expect(result).toEqual(overview)
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 503, body: { type: 'UNAVAILABLE', detail: 'Try later.' } }))

    const error = await refusal(() => route.default(makeEvent()))

    expect(error).toMatchObject({ statusCode: 503, statusMessage: 'Try later.', data: { code: 'UNAVAILABLE' } })
  })
})
