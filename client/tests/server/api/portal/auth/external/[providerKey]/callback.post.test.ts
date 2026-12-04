/**
 * Tests for `POST /api/portal/auth/external/:providerKey/callback`: it takes the provider's `form_post` return, completes the round trip with the
 * backend (parameters and binding token, no bearer) and redirects, answering with no body.
 *
 * @module tests/server/api/portal/auth/external/[providerKey]/callback.post.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'
import { EXTERNAL_BINDING_COOKIE } from '~/server/utils/externalBinding'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/auth/external/[providerKey]/callback.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/auth/external/:providerKey/callback', () => {
  it('completes the round trip with the parameters and the binding token, anonymously', async () => {
    backend.respondWith(() => ({ body: { outcome: 'TwoFactorRequired', pendingToken: 'p1' } }))

    const answer = await route.default(makeEvent({ params: { providerKey: 'google' }, body: { code: 'c1', state: 's1' }, cookies: { [EXTERNAL_BINDING_COOKIE]: 'bind-1' } }))

    expect(answer).toBe('/client/login#externalTwoFactor=p1')
    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/auth/external/google/complete')
    expect(backend.requests[0]?.headers['authorization']).toBeUndefined()
    expect(JSON.parse(backend.requests[0]?.body ?? '')).toEqual({ parameters: { code: 'c1', state: 's1' }, bindingToken: 'bind-1' })
  })

  it('clears the binding cookie, whatever the outcome', async () => {
    backend.respondWith(() => ({ status: 400, body: { type: 'EXTERNAL_STATE_INVALID', detail: 'x' } }))
    const event = makeEvent({ params: { providerKey: 'google' }, body: { code: 'c1', state: 's1' }, cookies: { [EXTERNAL_BINDING_COOKIE]: 'bind-1' } })

    await route.default(event)

    expect(event.deleted).toContain(EXTERNAL_BINDING_COOKIE)
  })

  it('redirects a refusal to the sign-in page with its code instead of showing the sentence', async () => {
    backend.respondWith(() => ({ status: 400, body: { type: 'EXTERNAL_STATE_INVALID', detail: 'Sentence.' } }))

    const answer = await route.default(makeEvent({ params: { providerKey: 'google' }, body: { code: 'c1', state: 's1' }, cookies: { [EXTERNAL_BINDING_COOKIE]: 'bind-1' } }))

    expect(answer).toBe('/client/login?externalError=EXTERNAL_STATE_INVALID')
  })

  it('refuses a key that is not an identifier with 400, and never calls the backend', async () => {
    const error = await refusal(async () => route.default(makeEvent({ params: { providerKey: '../x' } })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_ROUTE_PARAM' } })
    expect(backend.requests).toHaveLength(0)
  })
})
