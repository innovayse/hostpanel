/**
 * Tests for `GET /api/portal/public/status/incidents`: it forwards only a single `days` value and passes
 * the backend answer or refusal through.
 *
 * @module tests/server/api/portal/public/status/incidents.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend } from '../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/public/status/incidents.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/public/status/incidents', () => {
  it('requests the bare endpoint when no window is given', async () => {
    backend.respondWith(() => ({ body: [] }))

    await route.default(makeEvent())

    expect(backend.requests[0]?.url).toBe('/api/public/status/incidents')
  })

  it('forwards the days value and nothing else', async () => {
    backend.respondWith(() => ({ body: [] }))

    await route.default(makeEvent({ query: { days: '30', other: 'x' } }))

    expect(backend.requests[0]?.url).toBe('/api/public/status/incidents?days=30')
  })

  it('refuses a repeated days key with a coded 400 before calling the backend', async () => {
    const error = await refusal(() => route.default(makeEvent({ query: { days: ['30', '90'] } })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_QUERY' } })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes the backend refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 400, body: { type: 'VALIDATION_ERROR', detail: 'Bad window.' } }))

    const error = await refusal(() => route.default(makeEvent({ query: { days: '7' } })))

    expect(error).toMatchObject({ statusCode: 400, statusMessage: 'Bad window.', data: { code: 'VALIDATION_ERROR' } })
  })
})
