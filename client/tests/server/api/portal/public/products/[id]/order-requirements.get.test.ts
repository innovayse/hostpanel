/**
 * Tests for `GET /api/portal/public/products/:id/order-requirements`: it reads what an order for the product must carry
 * and writes no sentence of its own on a refusal.
 *
 * @module tests/server/api/portal/public/products/[id]/order-requirements.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend } from '../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/public/products/[id]/order-requirements.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/public/products/:id/order-requirements', () => {
  it('reads the backend endpoint and returns its answer', async () => {
    backend.respondWith(() => ({ body: { sshKeyRequired: true } }))

    const result = await route.default(makeEvent({ params: { id: '2' } }))

    expect(result).toEqual({ sshKeyRequired: true })
    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/public/products/2/order-requirements')
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 404, body: { type: 'PRODUCT_NOT_FOUND', detail: 'No such product.' } }))

    const error = await refusal(async () => route.default(makeEvent({ params: { id: '2' } })))

    expect(error).toMatchObject({ statusCode: 404, statusMessage: 'No such product.', data: { code: 'PRODUCT_NOT_FOUND' } })
  })
})
