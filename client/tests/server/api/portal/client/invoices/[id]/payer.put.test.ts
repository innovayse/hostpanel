/**
 * Tests for `PUT /api/portal/client/invoices/:id/payer`: it calls the backend `PUT /me/invoices/7/payer` with the session bearer.
 *
 * @module tests/server/api/portal/client/invoices/[id]/payer.put.test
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
  route = await import('~/server/api/portal/client/invoices/[id]/payer.put')
})

afterEach(async () => {
  await backend.close()
})

describe('PUT /api/portal/client/invoices/:id/payer', () => {
  it('calls the backend endpoint with the session bearer', async () => {
    backend.respondWith(() => ({ status: 204 }))
    const payer = { firstName: 'A', lastName: 'B', phone: '+1', email: 'a@b.test' }

    await route.default(makeEvent({ params: { id: '7' }, body: { payer, extra: true }, cookies: await signedIn('jwt') }))

    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({ payer })
    expect(backend.requests[0]?.method).toBe('PUT')
    expect(backend.requests[0]?.url).toBe('/api/me/invoices/7/payer')
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
  })

  it('refuses an id that is not a number before the backend is asked', async () => {
    const error = await refusal(async () => route.default(makeEvent({ params: { id: '7/../x' }, body: {}, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_ROUTE_PARAM' } })
    expect(backend.requests).toHaveLength(0)
  })
})
