/**
 * Tests for `POST /api/portal/client/services/:id/certificate`: it forwards only the fields the order command accepts,
 * refuses a malformed body before the backend, and passes the answer and the refusals of the backend through.
 *
 * @module tests/server/api/portal/client/services/[id]/certificate.post.test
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

/** A domain-validated order body, as forwarded. */
const ORDER = { csrPem: 'CSR', sans: ['www.example.com'], dcvMethod: 'Email', approverEmail: 'admin@example.com', approverEmails: null, organization: null }

/** An organisation, as forwarded. */
const ORGANIZATION = {
  organizationName: 'Example Ltd',
  addressLine: '1 Main St',
  city: 'Yerevan',
  region: null,
  postalCode: '0010',
  countryCode: 'AM',
  phone: '+37410000000',
  contactName: 'Ann Lee',
  contactEmail: 'ann@example.com',
  contactPhone: '+37410000001',
  givenName: 'Ann',
  familyName: 'Lee',
  organizationDivision: null,
}

beforeEach(async () => {
  backend = await startBackend()
  route = await import('~/server/api/portal/client/services/[id]/certificate.post')
})

afterEach(async () => {
  await backend.close()
})

/**
 * Sends one order to the route.
 *
 * @param body - The request body.
 * @returns What the route answers.
 */
const send = async (body: unknown): Promise<unknown> =>
  route.default(makeEvent({ method: HttpMethod.Post, params: { id: '7' }, body, cookies: await signedIn('jwt') }))

describe('POST /api/portal/client/services/:id/certificate', () => {
  it('posts the order to the backend and returns the answer', async () => {
    backend.respondWith(() => ({ body: { status: 'Submitting' } }))

    const result = await send(ORDER)

    expect(backend.requests[0]?.method).toBe('POST')
    expect(backend.requests[0]?.url).toBe('/api/me/services/7/certificate')
    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual(ORDER)
    expect(result).toEqual({ status: 'Submitting' })
  })

  it('forwards only the known fields of the order and of the organisation', async () => {
    await send({
      ...ORDER,
      serviceId: 99,
      extra: 'x',
      approverEmails: { 'www.example.com': 'hostmaster@example.com' },
      organization: { ...ORGANIZATION, secret: 'x' },
    })

    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({
      ...ORDER,
      approverEmails: { 'www.example.com': 'hostmaster@example.com' },
      organization: ORGANIZATION,
    })
  })

  it('fills the absent optional fields with null', async () => {
    await send({ csrPem: 'CSR', sans: [], dcvMethod: 'DnsTxt' })

    expect(JSON.parse(backend.requests[0]?.body ?? '{}')).toEqual({
      csrPem: 'CSR', sans: [], dcvMethod: 'DnsTxt', approverEmail: null, approverEmails: null, organization: null,
    })
  })

  it.each([
    ['no body', undefined],
    ['a non-string CSR', { ...ORDER, csrPem: 5 }],
    ['names that are not a list', { ...ORDER, sans: 'www.example.com' }],
    ['a name that is not a string', { ...ORDER, sans: [5] }],
    ['an unknown validation method', { ...ORDER, dcvMethod: 'Fax' }],
    ['a non-string approver', { ...ORDER, approverEmail: 5 }],
    ['a non-string approver per name', { ...ORDER, approverEmails: { 'www.example.com': 5 } }],
    ['an organisation that is not an object', { ...ORDER, organization: 'Example Ltd' }],
    ['an organisation missing a required field', { ...ORDER, organization: { ...ORGANIZATION, city: undefined } }],
    ['an organisation with a non-string optional field', { ...ORDER, organization: { ...ORGANIZATION, region: 5 } }],
  ])('refuses %s with 400 before reaching the backend', async (_name, body) => {
    const error = await refusal(async () => send(body))

    expect(error).toMatchObject({ statusCode: 400, data: { code: 'BAD_BODY' } })
    expect(backend.requests).toHaveLength(0)
  })

  it('passes a refusal through with its code and sentence', async () => {
    backend.respondWith(() => ({ status: 400, body: { type: 'CERTIFICATE_PRIVATE_KEY_REFUSED', detail: 'Never send a private key.' } }))

    const error = await refusal(async () => send(ORDER))

    expect(error).toMatchObject({ statusCode: 400, statusMessage: 'Never send a private key.', data: { code: 'CERTIFICATE_PRIVATE_KEY_REFUSED' } })
  })
})
