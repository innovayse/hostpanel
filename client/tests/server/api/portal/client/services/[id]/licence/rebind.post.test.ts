/**
 * Tests for `POST /api/portal/client/services/:id/licence/rebind`: it forwards only `binding`, refuses a
 * non-string one before the backend, and passes the answer and the refusals of the backend through.
 *
 * @module tests/server/api/portal/client/services/[id]/licence/rebind.post.test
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
  route = await import('~/server/api/portal/client/services/[id]/licence/rebind.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/client/services/:id/licence/rebind', () => {
  it('posts only the address and returns the answer', async () => {
    backend.respondWith(() => ({ body: { binding: '203.0.113.9' } }))
    const event = makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body: { binding: '203.0.113.9', other: 'x' }, cookies: await signedIn('jwt') })

    const result = await route.default(event)

    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/licence/rebind')
    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({ binding: '203.0.113.9' })
    expect(result).toEqual({ binding: '203.0.113.9' })
  })

  it.each([
    ['a non-string address', { binding: 5 }],
    ['a missing address', {}],
    ['no body', undefined],
  ])('refuses %s with 400 before reaching the backend', async (_name, body) => {
    const error = await refusal(async () => route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_BODY' } })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes a refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 400, body: { type: 'LICENCE_BINDING_INVALID', detail: 'Not an address.' } }))

    const error = await refusal(async () => route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body: { binding: 'x' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400, statusMessage: 'Not an address.', data: { code: 'LICENCE_BINDING_INVALID' } })
  })
})
