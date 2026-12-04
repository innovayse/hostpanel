/**
 * Tests for `GET /api/portal/client/services/:id/locations`: it reads the signed-in `me/services/{id}/locations` endpoint and writes no sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/client/services/[id]/locations.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/[id]/locations.get')
})

afterEach(async () => {
  await backend.close()
})

describe('service locations route', () => {
  it('reads the backend endpoint and returns its answer', async () => {
    backend.respondWith(() => ({ body: [{ id: 'eu-1', name: 'Frankfurt' }] }))

    const result = await route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') }))

    expect(result).toEqual([{ id: 'eu-1', name: 'Frankfurt' }])
    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/locations')
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 404, body: { type: 'SERVICE_NOT_FOUND', detail: 'Not found.' } }))

    const error = await refusal(async () => route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 404, statusMessage: 'Not found.', data: { code: 'SERVICE_NOT_FOUND' } })
  })
})
