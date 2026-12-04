/**
 * Tests for `PUT /api/portal/client/notification-consents`: only the kind and the choice are
 * forwarded, anything else in the body is dropped, and a bad kind or choice is refused before the backend.
 *
 * @module tests/server/api/portal/client/notification-consents.put.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../helpers/bffHarness'
import type { StubServer } from '../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend(() => ({ body: [{ addressKind: 'Phone', granted: true }] }))
  route = await import('~/server/api/portal/client/notification-consents.put')
})

afterEach(async () => {
  await backend.close()
})

describe('PUT /api/portal/client/notification-consents', () => {
  it('forwards only the kind and the choice, with the bearer and language', async () => {
    const result = await route.default(makeEvent({
      body: { addressKind: 'Phone', granted: true, clientId: 9, extra: 'x' },
      cookies: await signedIn('jwt'),
      headers: { 'x-language': 'ru' },
    }))

    expect(result).toEqual([{ addressKind: 'Phone', granted: true }])
    expect(backend.requests.map(request => `${request.method} ${request.url}`)).toEqual(['PUT /api/clients/me/notification-consents'])
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
    expect(backend.requests[0]?.headers['x-language']).toBe('ru')
    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({ addressKind: 'Phone', granted: true })
  })

  it.each([
    ['an unknown kind', { addressKind: 'Fax', granted: true }],
    ['a lowercase kind', { addressKind: 'phone', granted: true }],
    ['a missing kind', { granted: true }],
    ['a non-boolean choice', { addressKind: 'Email', granted: 'yes' }],
    ['a missing choice', { addressKind: 'Email' }],
    ['no body', undefined],
  ])('refuses %s with 400 before reaching the backend', async (_name, body) => {
    const error = await refusal(async () => route.default(makeEvent({ body, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400 })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes a backend refusal through', async () => {
    backend.respondWith(() => ({ status: 400, body: { type: 'VALIDATION_ERROR', detail: 'Invalid.' } }))

    const error = await refusal(async () => route.default(makeEvent({ body: { addressKind: 'Email', granted: false }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'VALIDATION_ERROR' } })
  })
})
