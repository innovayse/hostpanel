/**
 * Tests for `GET /api/portal/auth/external/:providerKey/icon`: it fetches the provider's icon from the backend, hands the
 * bytes back under the declared type with the headers that keep an image from being run, and never lets a malformed key
 * reach the backend.
 *
 * @module tests/server/api/portal/auth/external/[providerKey]/icon.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

/** What the stub answers with: a small SVG as the backend sends it. */
const iconReply = () => ({
  body: '<svg xmlns="http://www.w3.org/2000/svg"/>',
  headers: { 'content-type': 'image/svg+xml', 'cache-control': 'public, max-age=60' },
})

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/auth/external/[providerKey]/icon.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/auth/external/:providerKey/icon', () => {
  it('asks the backend for the provider icon', async () => {
    backend.respondWith(iconReply)

    await route.default(makeEvent({ params: { providerKey: 'google' } }))

    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/auth/external/google/icon')
  })

  it('returns the bytes under the declared type, with nosniff and a sandboxing policy', async () => {
    backend.respondWith(iconReply)
    const event = makeEvent({ params: { providerKey: 'google' } })

    const result = await route.default(event)

    expect((result as Buffer).toString('utf8')).toBe('<svg xmlns="http://www.w3.org/2000/svg"/>')
    expect(event.responseHeaders).toMatchObject({
      'content-type': 'image/svg+xml',
      'cache-control': 'public, max-age=60',
      'x-content-type-options': 'nosniff',
      'content-security-policy': "sandbox; default-src 'none'; style-src 'unsafe-inline'",
    })
  })

  it('caches for an hour when the backend names no caching rule', async () => {
    backend.respondWith(() => ({ body: '<svg/>', headers: { 'content-type': 'image/svg+xml' } }))
    const event = makeEvent({ params: { providerKey: 'google' } })

    await route.default(event)

    expect(event.responseHeaders['cache-control']).toBe('public, max-age=3600')
  })

  it('refuses a key that is not an identifier with 400, and never calls the backend', async () => {
    const error = await refusal(async () => route.default(makeEvent({ params: { providerKey: '../x' } })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_ROUTE_PARAM' } })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes a 404 refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 404, body: { type: 'EXTERNAL_PROVIDER_ICON_NOT_FOUND', detail: 'No icon.' } }))

    const error = await refusal(async () => route.default(makeEvent({ params: { providerKey: 'google' } })))

    expect(error).toMatchObject({ statusCode: 404, statusMessage: 'No icon.', data: { code: 'EXTERNAL_PROVIDER_ICON_NOT_FOUND' } })
  })
})
