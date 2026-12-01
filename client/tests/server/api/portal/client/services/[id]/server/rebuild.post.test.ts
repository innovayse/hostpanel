/**
 * Tests for `POST /api/portal/client/services/:id/server/rebuild`: it forwards only `imageId`, marks
 * the secret answer `no-store` and passes the refusals of the backend through.
 *
 * @module tests/server/api/portal/client/services/[id]/server/rebuild.post.test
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
  route = await import('~/server/api/portal/client/services/[id]/server/rebuild.post')
})

afterEach(async () => {
  await backend.close()
})

describe('POST /api/portal/client/services/:id/server/rebuild', () => {
  it('posts only the image id, returns the password and forbids caching it', async () => {
    backend.respondWith(() => ({ body: { password: 'Gen3rated!' } }))
    const event = makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body: { imageId: 'img-1', server: 'other' }, cookies: await signedIn('jwt') })

    const result = await route.default(event)

    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/server/rebuild')
    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({ imageId: 'img-1' })
    expect(result).toEqual({ password: 'Gen3rated!' })
    expect(event.responseHeaders['Cache-Control']).toBe('no-store')
  })

  it('sends an empty image id for a non-string one and leaves the verdict to the backend', async () => {
    await route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body: { imageId: 5 }, cookies: await signedIn('jwt') }))

    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({ imageId: '' })
  })

  it('passes a refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'VIRTUAL_SERVER_IMAGE_UNKNOWN', detail: 'Unknown image.' } }))

    const error = await refusal(async () => route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body: { imageId: 'x' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 409, statusMessage: 'Unknown image.', data: { code: 'VIRTUAL_SERVER_IMAGE_UNKNOWN' } })
  })
})
