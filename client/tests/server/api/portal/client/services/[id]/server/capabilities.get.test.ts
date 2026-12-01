/**
 * Tests for `GET /api/portal/client/services/:id/server/capabilities`: it forwards only the service id and
 * passes the answer and the refusals of the backend through.
 *
 * @module tests/server/api/portal/client/services/[id]/server/capabilities.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../../helpers/stubServer'
import { HttpMethod } from '~/types/httpmethod'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/[id]/server/capabilities.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/client/services/:id/server/capabilities', () => {
  it('reads the backend resource of the service and returns its answer', async () => {
    backend.respondWith(() => ({ body: { marker: 'capabilities' } }))

    const result = await route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') }))

    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/server/capabilities')
    expect(result).toEqual({ marker: 'capabilities' })
  })

  it('refuses a malformed service id before asking the backend', async () => {
    const error = await refusal(async () => route.default(makeEvent({ params: { id: 'abc' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400 })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'SERVICE_NOT_VIRTUAL_SERVER', detail: 'Not a virtual server.' } }))

    const error = await refusal(async () => route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 409, statusMessage: 'Not a virtual server.', data: { code: 'SERVICE_NOT_VIRTUAL_SERVER' } })
  })
})
