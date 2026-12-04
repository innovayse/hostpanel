/**
 * Tests for `POST /api/portal/auth/external/:providerKey/link`: it starts linking the provider to the signed-in account, keeps the binding token in an
 * HttpOnly cookie instead of the answer, and writes no sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/auth/external/[providerKey]/link.post.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, signedIn, startBackend } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'
import { EXTERNAL_BINDING_COOKIE } from '~/server/utils/externalBinding'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/auth/external/[providerKey]/link.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/auth/external/:providerKey/link', () => {
  it('forwards the body with the bearer token and answers with the authorization address only', async () => {
    backend.respondWith(() => ({ body: { authorizationUrl: 'https://idp.example/auth', bindingToken: 'bind-1' } }))
    const event = makeEvent({ params: { providerKey: 'google' }, body: { returnPath: '/client/dashboard' }, cookies: await signedIn('jwt') })

    const result = await route.default(event)

    expect(result).toEqual({ authorizationUrl: 'https://idp.example/auth' })
    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/auth/external/google/link')
    expect(JSON.parse(backend.requests[0]?.body ?? '')).toEqual({ returnPath: '/client/dashboard' })
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
  })

  it('keeps the binding token in a cross-site HttpOnly cookie', async () => {
    backend.respondWith(() => ({ body: { authorizationUrl: 'https://idp.example/auth', bindingToken: 'bind-1' } }))
    const event = makeEvent({ params: { providerKey: 'google' }, body: {}, cookies: await signedIn('jwt') })

    await route.default(event)

    expect(event.written[EXTERNAL_BINDING_COOKIE]?.value).toBe('bind-1')
    expect(event.written[EXTERNAL_BINDING_COOKIE]?.options).toMatchObject({ httpOnly: true, secure: true, sameSite: 'none', path: '/' })
  })

  it('refuses a body that is not an object with 400, and never calls the backend', async () => {
    const error = await refusal(async () => route.default(makeEvent({ params: { providerKey: 'google' }, body: 'x', cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_BODY' } })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes the backend refusal through and sets no cookie', async () => {
    backend.respondWith(() => ({ status: 404, body: { type: 'EXTERNAL_PROVIDER_NOT_FOUND', detail: 'No such provider.' } }))
    const event = makeEvent({ params: { providerKey: 'nope' }, body: {}, cookies: await signedIn('jwt') })

    const error = await refusal(async () => route.default(event))

    expect(error).toMatchObject({ statusCode: 404, statusMessage: 'No such provider.', data: { code: 'EXTERNAL_PROVIDER_NOT_FOUND' } })
    expect(event.written).toEqual({})
  })
})
