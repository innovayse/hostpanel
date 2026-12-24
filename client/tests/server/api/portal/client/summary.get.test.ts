/**
 * Tests for `GET /api/portal/client/summary`: it calls the backend `GET /clients/me/summary` with the session bearer and returns the backend's answer untouched.
 *
 * @module tests/server/api/portal/client/summary.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../helpers/bffHarness'
import type { StubServer } from '../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/summary.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/client/summary', () => {
  it('calls the backend endpoint and returns its answer', async () => {
    const summary = { unpaidInvoices: 2, services: 3, domains: null }
    backend.respondWith(() => ({ body: summary }))

    const result = await route.default(makeEvent({ cookies: await signedIn('jwt') }))

    expect(result).toEqual(summary)
    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/clients/me/summary')
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 403, body: { type: 'SOME_REFUSAL', detail: 'Refused by the backend.' } }))

    const error = await refusal(async () => route.default(makeEvent({ cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 403, statusMessage: 'Refused by the backend.', data: { code: 'SOME_REFUSAL' } })
  })
})
