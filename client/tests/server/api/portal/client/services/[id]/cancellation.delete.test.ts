/**
 * Tests for `DELETE /api/portal/client/services/:id/cancellation`: it withdraws the open
 * cancellation request on the signed-in backend endpoint, answers 204 with no body and passes a
 * backend refusal through with its code.
 *
 * @module tests/server/api/portal/client/services/[id]/cancellation.delete.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'
import { HttpMethod } from '~/types/httpmethod'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/[id]/cancellation.delete')
})

afterEach(async () => {
  await backend.close()
})

describe('DELETE /api/portal/client/services/:id/cancellation', () => {
  it('withdraws the request on the backend and answers 204 with no body', async () => {
    backend.respondWith(() => ({ status: 204 }))
    const event = makeEvent({ method: HttpMethod.Delete, params: { id: '7' }, cookies: await signedIn('jwt') })

    const result = await route.default(event)

    expect(backend.requests[0]?.method).toBe('DELETE')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/cancellation')
    expect(backend.requests[0]?.headers['authorization']).toBe('Bearer jwt')
    expect(event.status).toBe(204)
    expect(result).toBeNull()
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'SOME_REFUSAL', detail: 'Refused by the backend.' } }))

    const error = await refusal(async () =>
      route.default(makeEvent({ method: HttpMethod.Delete, params: { id: '7' }, cookies: await signedIn('jwt') })),
    )

    expect(error).toMatchObject({ statusCode: 409, statusMessage: 'Refused by the backend.', data: { code: 'SOME_REFUSAL' } })
  })
})
