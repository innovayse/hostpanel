/**
 * Tests for `POST /api/portal/client/services/:id/server/force-power-off`: it forwards no body, answers 204 and
 * passes the refusals of the backend through.
 *
 * @module tests/server/api/portal/client/services/[id]/server/force-power-off.post.test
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
  route = await import('~/server/api/portal/client/services/[id]/server/force-power-off.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/client/services/:id/server/force-power-off', () => {
  it('posts the action with no body and answers 204', async () => {
    const event = makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body: { imageId: 'ignored' }, cookies: await signedIn('jwt') })

    const result = await route.default(event)

    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/server/force-power-off')
    expect(event.status).toBe(204)
    expect(result).toBeNull()
  })

  it('passes a refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'PANEL_OPERATION_NOT_SUPPORTED', detail: 'Not supported.' } }))

    const error = await refusal(async () => route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 409, statusMessage: 'Not supported.', data: { code: 'PANEL_OPERATION_NOT_SUPPORTED' } })
  })
})
