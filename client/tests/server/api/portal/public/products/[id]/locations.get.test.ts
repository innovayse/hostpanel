/**
 * Tests for `GET /api/portal/public/products/:id/locations`: it forwards to the backend's route for the product's locations,
 * refuses a malformed id before the backend is asked, and passes a refusal through with its code.
 *
 * @module tests/server/api/portal/public/products/[id]/locations.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'

/** A location as the backend answers it. */
const FRANKFURT = { id: 'loc-fra', name: 'Frankfurt', countryCode: 'DE', city: 'Frankfurt', availablePlans: null }

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend(() => ({ body: [FRANKFURT] }))
  route = await import('~/server/api/portal/public/products/[id]/locations.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/public/products/:id/locations', () => {
  it('asks the backend for the product\'s locations and returns them as sent', async () => {
    const result = await route.default(makeEvent({ params: { id: '7' }, headers: { 'x-language': 'hy' } }))

    expect(backend.requests[0]?.url).toBe('/api/public/products/7/locations')
    expect(backend.requests[0]?.headers['x-language']).toBe('hy')
    expect(result).toEqual([FRANKFURT])
  })

  it('refuses a malformed id without asking the backend', async () => {
    const error = await refusal(() => route.default(makeEvent({ params: { id: '../7' } })))

    expect(error).toMatchObject({ statusCode: 400 })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes a refusal for a product that is not on sale through with its code', async () => {
    backend.respondWith(() => ({ status: 404, body: { type: 'PRODUCT_NOT_FOUND', detail: 'Product not found.' } }))

    const error = await refusal(() => route.default(makeEvent({ params: { id: '7' } })))

    expect(error).toMatchObject({ statusCode: 404, data: { code: 'PRODUCT_NOT_FOUND' } })
  })
})
