/**
 * Tests for `POST /api/portal/client/services/:id/reinstall`: it asks the backend to reinstall the service with the
 * session bearer and writes no sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/client/services/[id]/reinstall.post.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, signedIn, startBackend } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/[id]/reinstall.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/client/services/:id/reinstall', () => {
  it('posts to the backend reinstall endpoint and returns its answer', async () => {
    backend.respondWith(() => ({ body: { status: 'Pending' } }))

    const result = await route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') }))

    expect(result).toEqual({ status: 'Pending' })
    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/reinstall')
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'SERVICE_NOT_ACTIVE', detail: 'The service is not active.' } }))

    const error = await refusal(async () => route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 409, statusMessage: 'The service is not active.', data: { code: 'SERVICE_NOT_ACTIVE' } })
  })
})
