/**
 * Tests for `POST /api/portal/client/services/trial`: it forwards to the signed-in backend endpoint and writes no sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/client/services/trial.post.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/trial.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/client/services/trial', () => {
  it('posts to the backend endpoint', async () => {
    await route.default(makeEvent({ body: { productId: 3, locationId: 'fra' }, cookies: await signedIn('jwt') }))

    expect(backend.requests[0]?.url).toBe('/api/me/services/trial')
    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({ productId: 3, locationId: 'fra' })
  })

  it('writes no sentence of its own when the backend refuses', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'ORDER_TRIAL_ALREADY_USED', detail: 'Already used.' } }))

    const error = await refusal(async () => route.default(makeEvent({ body: { productId: 3, locationId: 'fra' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 409, statusMessage: 'Already used.', data: { code: 'ORDER_TRIAL_ALREADY_USED' } })
  })
})
