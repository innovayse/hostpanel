/**
 * Tests for `GET /api/portal/auth/external-logins`: it reads the signed-in client's linked sign-ins and writes no
 * sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/auth/external-logins/index.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, signedIn, startBackend } from '../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/auth/external-logins/index.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/auth/external-logins', () => {
  it('reads the linked sign-ins with the bearer token and returns the answer', async () => {
    backend.respondWith(() => ({ body: { logins: [], hasPassword: true } }))

    const result = await route.default(makeEvent({ cookies: await signedIn('jwt') }))

    expect(result).toEqual({ logins: [], hasPassword: true })
    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/auth/me/external-logins')
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 403, body: { type: 'FORBIDDEN', detail: 'Not allowed.' } }))

    const error = await refusal(async () => route.default(makeEvent({ cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 403, statusMessage: 'Not allowed.', data: { code: 'FORBIDDEN' } })
  })
})
