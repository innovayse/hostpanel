/**
 * Tests for `server/utils/certificateBody.ts`: a certificate order or reissue body is reduced to the fields the backend
 * accepts, and a body or field of the wrong shape is a coded 400 with no sentence.
 *
 * @module tests/server/utils/certificateBody.test
 */

import { describe, expect, it } from 'vitest'
import { makeEvent, refusal } from '../../helpers/bffHarness'
import { readCertificateOrder, readCertificateRequest } from '~/server/utils/certificateBody'
import { BAD_BODY } from '~/server/utils/readBodyObject'

/** A valid reissue body. */
const REQUEST = { csrPem: 'CSR', sans: ['www.example.com'], dcvMethod: 'Email', approverEmail: 'admin@example.com', approverEmails: { 'www.example.com': 'www@example.com' } }

/** A valid organisation. */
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
  organizationDivision: null
}

/**
 * Reads a reissue body and returns what the reader refused with.
 *
 * @param body - The body.
 * @returns The refusal.
 */
const refusedRequest = (body: unknown) => refusal(() => readCertificateRequest(makeEvent({ body })))

describe('readCertificateRequest', () => {
  it('keeps the known fields and drops the rest', async () => {
    const result = await readCertificateRequest(makeEvent({ body: { ...REQUEST, extra: 'x', isAdmin: true } }))

    expect(result).toEqual(REQUEST)
  })

  it('defaults the optional approvers to null', async () => {
    const result = await readCertificateRequest(makeEvent({ body: { csrPem: 'CSR', sans: [], dcvMethod: 'Http' } }))

    expect(result).toEqual({ csrPem: 'CSR', sans: [], dcvMethod: 'Http', approverEmail: null, approverEmails: null })
  })

  it.each([
    ['no body', undefined],
    ['a string body', 'x'],
    ['a CSR that is not text', { ...REQUEST, csrPem: 7 }],
    ['names that are not a list', { ...REQUEST, sans: 'www.example.com' }],
    ['a name that is not text', { ...REQUEST, sans: [1] }],
    ['an unknown proof method', { ...REQUEST, dcvMethod: 'Carrier' }],
    ['a method that is not text', { ...REQUEST, dcvMethod: 1 }],
    ['an approver that is not text', { ...REQUEST, approverEmail: 5 }],
    ['approvers that are not a map', { ...REQUEST, approverEmails: ['a'] }],
    ['an approver of a name that is not text', { ...REQUEST, approverEmails: { a: 1 } }]
  ])('refuses %s with a coded 400 and no sentence', async (_name, body) => {
    const error = await refusedRequest(body)

    expect(error).toMatchObject({ statusCode: 400, data: { code: BAD_BODY } })
    expect(error['statusMessage']).toBeUndefined()
  })
})

describe('readCertificateOrder', () => {
  it('adds the organisation, picking only its known fields', async () => {
    const result = await readCertificateOrder(makeEvent({ body: { ...REQUEST, organization: { ...ORGANIZATION, extra: 'x' } } }))

    expect(result).toEqual({ ...REQUEST, organization: ORGANIZATION })
  })

  it('takes an absent organisation as null', async () => {
    const result = await readCertificateOrder(makeEvent({ body: REQUEST }))

    expect(result.organization).toBeNull()
  })

  it.each([
    ['an organisation that is not an object', { ...REQUEST, organization: 'x' }],
    ['an organisation without a required field', { ...REQUEST, organization: { ...ORGANIZATION, city: undefined } }],
    ['an optional organisation field that is not text', { ...REQUEST, organization: { ...ORGANIZATION, region: 3 } }]
  ])('refuses %s with a coded 400', async (_name, body) => {
    const error = await refusal(() => readCertificateOrder(makeEvent({ body })))

    expect(error).toMatchObject({ statusCode: 400, data: { code: BAD_BODY } })
  })
})
