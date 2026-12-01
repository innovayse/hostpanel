/**
 * Tests for `POST /api/portal/client/services/:id/server/root-password`: it forwards no body, marks the secret
 * answer `no-store` and passes the refusals of the backend through.
 *
 * @module tests/server/api/portal/client/services/[id]/server/root-password.post.test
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
  route = await import('~/server/api/portal/client/services/[id]/server/root-password.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/client/services/:id/server/root-password', () => {
  it('posts with no body, returns the answer and forbids caching it', async () => {
    backend.respondWith(() => ({ body: { secret: 'value' } }))
    const event = makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body: { extra: 1 }, cookies: await signedIn('jwt') })

    const result = await route.default(event)

    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/server/root-password')
    expect(result).toEqual({ secret: 'value' })
    expect(event.responseHeaders['Cache-Control']).toBe('no-store')
  })

  it('passes a refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 502, body: { type: 'VIRTUAL_SERVER_ACTION_UPSTREAM_FAILED', detail: 'Provider failed.' } }))

    const error = await refusal(async () => route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 502, statusMessage: 'Provider failed.', data: { code: 'VIRTUAL_SERVER_ACTION_UPSTREAM_FAILED' } })
  })
})
