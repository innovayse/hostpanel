/**
 * Tests for `GET /api/portal/client/notification-consents`: the backend list passes through as sent,
 * with the caller's bearer and language, and refusals pass through.
 *
 * @module tests/server/api/portal/client/notification-consents.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../helpers/bffHarness'
import type { StubServer } from '../../../../helpers/stubServer'

/** The consents the backend answers with. */
const consents = [
  { addressKind: 'Phone', offered: true, hasAddress: true, granted: false, grantedAt: null, revokedAt: null, addressChangedAt: null },
  { addressKind: 'Email', offered: false, hasAddress: true, granted: false, grantedAt: null, revokedAt: null, addressChangedAt: null },
]

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend(() => ({ body: consents }))
  route = await import('~/server/api/portal/client/notification-consents.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/client/notification-consents', () => {
  it('returns the backend list unchanged, with the bearer and language', async () => {
    const result = await route.default(makeEvent({ cookies: await signedIn('jwt'), headers: { 'x-language': 'de' } }))

    expect(result).toEqual(consents)
    expect(backend.requests.map(request => `${request.method} ${request.url}`)).toEqual(['GET /api/clients/me/notification-consents'])
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
    expect(backend.requests[0]?.headers['x-language']).toBe('de')
  })

  it('passes the backend refusal through', async () => {
    backend.respondWith(() => ({ status: 403, body: { type: 'FORBIDDEN', detail: 'No.' } }))

    const error = await refusal(async () => route.default(makeEvent({ cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 403 })
  })
})
