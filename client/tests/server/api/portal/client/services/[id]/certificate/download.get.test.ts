/**
 * Tests for `GET /api/portal/client/services/:id/certificate/download`: it forwards only the service id and passes
 * the answer and the refusals of the backend through.
 *
 * @module tests/server/api/portal/client/services/[id]/certificate/download.get.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, refusal, startBackend, signedIn } from '../../../../../../../helpers/bffHarness'
import type { RouteModule } from '../../../../../../../helpers/bffHarness'
import type { StubServer } from '../../../../../../../helpers/stubServer'

/** The stub playing the C# API. */
let backend: StubServer

/** The route under test. */
let route: RouteModule

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/[id]/certificate/download.get')
})

afterEach(async () => {
  await backend.close()
})

describe('GET /api/portal/client/services/:id/certificate/download', () => {
  it('reads the issued files of the service and returns them', async () => {
    backend.respondWith(() => ({ body: { certificatePem: 'LEAF', chainPem: 'CHAIN' } }))

    const result = await route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') }))

    expect(backend.requests[0]?.method).toBe('GET')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/certificate/download')
    expect(result).toEqual({ certificatePem: 'LEAF', chainPem: 'CHAIN' })
  })

  it('passes the refusal of a certificate that is not issued through', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'CERTIFICATE_NOT_ISSUED', detail: 'Not issued.' } }))

    const error = await refusal(async () => route.default(makeEvent({ params: { id: '7' }, cookies: await signedIn('jwt') })))

    expect(error).toMatchObject({ statusCode: 409, data: { code: 'CERTIFICATE_NOT_ISSUED' } })
  })
})
