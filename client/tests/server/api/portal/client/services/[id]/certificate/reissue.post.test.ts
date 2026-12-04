/**
 * Tests for `POST /api/portal/client/services/:id/certificate/reissue`: it forwards only the fields the reissue
 * command accepts, refuses a malformed body before the backend, and passes the answer and the refusals of the backend
 * through.
 *
 * @module tests/server/api/portal/client/services/[id]/certificate/reissue.post.test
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

/** A reissue body, as forwarded. */
const REQUEST = { csrPem: 'CSR', sans: [], dcvMethod: 'Cname', approverEmail: null, approverEmails: null }

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/[id]/certificate/reissue.post')
})

afterEach(async () => {
  await backend.close()
})

/**
 * Sends one reissue to the route.
 *
 * @param body - The request body.
 * @returns What the route answers.
 */
const send = async (body: unknown): Promise<unknown> =>
  route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body, cookies: await signedIn('jwt') }))

describe('POST /api/portal/client/services/:id/certificate/reissue', () => {
  it('posts the request to the backend and returns the answer', async () => {
    backend.respondWith(() => ({ body: { status: 'Validating' } }))

    const result = await send(REQUEST)

    expect(backend.requests[0]?.url).toBe('/api/me/services/7/certificate/reissue')
    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual(REQUEST)
    expect(result).toEqual({ status: 'Validating' })
  })

  it('forwards only the known fields, never an organisation or a service id', async () => {
    await send({ ...REQUEST, serviceId: 99, organization: { organizationName: 'x' }, extra: 'x' })

    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual(REQUEST)
  })

  it.each([
    ['no body', undefined],
    ['a missing CSR', { sans: [], dcvMethod: 'Cname' }],
    ['names that are not a list', { ...REQUEST, sans: null }],
    ['an unknown validation method', { ...REQUEST, dcvMethod: 'cname' }],
    ['a non-string approver', { ...REQUEST, approverEmail: true }],
    ['an approver map that is not an object', { ...REQUEST, approverEmails: ['a@example.com'] }],
  ])('refuses %s with 400 before reaching the backend', async (_name, body) => {
    const error = await refusal(async () => send(body))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_BODY' } })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes a refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 409, body: { type: 'CERTIFICATE_ORDER_STATE_INVALID', detail: 'Not issued yet.' } }))

    const error = await refusal(async () => send(REQUEST))

    expect(error).toMatchObject({ statusCode: 409, data: { code: 'CERTIFICATE_ORDER_STATE_INVALID' } })
  })
})
