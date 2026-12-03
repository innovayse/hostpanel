/**
 * Tests for `DELETE /api/portal/auth/external-logins/:providerKey`: it unlinks the provider with the session bearer and
 * writes no sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/auth/external-logins/[providerKey].delete.test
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
  route = await import('~/server/api/portal/auth/external-logins/[providerKey].delete')
})

afterEach(async () => {
  await backend.close()
})

describe('DELETE /api/portal/auth/external-logins/:providerKey', () => {
  it('unlinks the provider with the bearer token and returns the answer', async () => {
    backend.respondWith(() => ({ body: { providerKey: 'google' } }))

    const result = await route.default(makeEvent({ params: { providerKey: 'google' }, cookies: await signedIn('jwt') }))

    expect(result).toEqual({ providerKey: 'google' })
    expect(backend.requests[0]?.method).toBe('DELETE')
    expect(backend.requests[0]?.url).toBe('/api/auth/me/external-logins/google')
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
  })

  it('refuses a key that is not an identifier with 400, and never calls the backend', async () => {
    const error = await refusal(async () => route.default(makeEvent({ params: { providerKey: '../x' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_ROUTE_PARAM' } })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'LAST_SIGN_IN_METHOD', detail: 'Keep one way to sign in.' } }))

    const error = await refusal(async () => route.default(makeEvent({ params: { providerKey: 'google' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 409, statusMessage: 'Keep one way to sign in.', data: { code: 'LAST_SIGN_IN_METHOD' } })
  })
})
