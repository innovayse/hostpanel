/**
 * Tests for `GET /api/portal/auth/external/providers`: it lists the sign-in providers without a session and writes no
 * sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/auth/external/providers.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend } from '../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/auth/external/providers.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/auth/external/providers', () => {
  it('reads the providers anonymously and returns the answer', async () => {
    backend.respondWith(() => ({ body: [{ providerKey: 'google', displayName: 'Google' }] }))

    const result = await route.default(makeEvent())

    expect(result).toEqual([{ providerKey: 'google', displayName: 'Google' }])
    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/auth/external/providers')
    expect(backend.requests[0]?.headers['authorization']).toBeUndefined()
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 503, body: { type: 'UNAVAILABLE', detail: 'Try later.' } }))

    const error = await refusal(async () => route.default(makeEvent()))

    expect(error).toMatchObject({ statusCode: 503, statusMessage: 'Try later.', data: { code: 'UNAVAILABLE' } })
  })
})
