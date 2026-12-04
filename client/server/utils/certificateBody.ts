/**
 * Body guards for the certificate order and reissue routes.
 *
 * Only the fields `SubmitMyCertificateCommand` and `ReissueMyCertificateCommand` accept are picked from the body, so
 * nothing else the browser sends (a `serviceId` among them) reaches the backend. A field of the wrong type is refused
 * here with a coded 400 and no sentence; the content itself (the CSR, the names, the addresses) is the backend's to
 * judge, and it answers its own refusal in the reader's language.
 *
 * @module server/utils/certificateBody
 */

import type { H3Event } from 'h3'
import { BAD_BODY, readBodyObject } from '~/server/utils/readBodyObject'
import { CertificateDcvMethod } from '~/types/servicecertificate'
import type { CertificateOrder, CertificateOrganization, CertificateRequest } from '~/types/servicecertificate'

/** The validation methods the backend knows. */
const DCV_METHODS: readonly string[] = Object.values(CertificateDcvMethod)

/** The organisation fields that must be strings. */
const ORGANIZATION_REQUIRED = ['organizationName', 'addressLine', 'city', 'countryCode', 'phone', 'contactName', 'contactEmail', 'contactPhone'] as const

/** The organisation fields that may be a string or null. */
const ORGANIZATION_OPTIONAL = ['region', 'postalCode', 'givenName', 'familyName', 'organizationDivision'] as const

/**
 * Refuses the request as malformed.
 *
 * @throws H3Error 400 carrying `data.code = BAD_BODY`.
 */
const refuse = (): never => {
  throw createError({ statusCode: 400, data: { code: BAD_BODY } })
}

/**
 * Tells whether a value is a plain object.
 *
 * @param value - The value to test.
 * @returns True for a non-array, non-null object.
 */
const isObject = (value: unknown): value is Record<string, unknown> =>
  value !== null && typeof value === 'object' && !Array.isArray(value)

/**
 * Reads a field that may be a string, null or absent.
 *
 * @param value - The field.
 * @returns The string, or null when absent.
 */
const optionalString = (value: unknown): string | null => {
  if (value === undefined || value === null) {
    return null
  }
  return typeof value === 'string' ? value : refuse()
}

/**
 * Reads the approver per name, a map of strings, null or absent.
 *
 * @param value - The field.
 * @returns The map, or null when absent.
 */
const readApproverEmails = (value: unknown): Record<string, string> | null => {
  if (value === undefined || value === null) {
    return null
  }
  if (!isObject(value)) {
    return refuse()
  }
  const emails: Record<string, string> = {}
  for (const [name, email] of Object.entries(value)) {
    emails[name] = typeof email === 'string' ? email : refuse()
  }
  return emails
}

/**
 * Reads the organisation, picking only its known fields.
 *
 * @param value - The field.
 * @returns The organisation, or null when absent.
 */
const readOrganization = (value: unknown): CertificateOrganization | null => {
  if (value === undefined || value === null) {
    return null
  }
  if (!isObject(value)) {
    return refuse()
  }
  const organization: Record<string, string | null> = {}
  for (const key of ORGANIZATION_REQUIRED) {
    const field = value[key]
    organization[key] = typeof field === 'string' ? field : refuse()
  }
  for (const key of ORGANIZATION_OPTIONAL) {
    organization[key] = optionalString(value[key])
  }
  return organization as unknown as CertificateOrganization
}

/**
 * Picks the fields a reissue carries from an already-read body.
 *
 * @param body - The request body.
 * @returns The request.
 */
const pickRequest = (body: Record<string, unknown>): CertificateRequest => {
  const { csrPem, sans, dcvMethod } = body
  if (typeof csrPem !== 'string') {
    return refuse()
  }
  if (!Array.isArray(sans) || !sans.every(name => typeof name === 'string')) {
    return refuse()
  }
  if (typeof dcvMethod !== 'string' || !DCV_METHODS.includes(dcvMethod)) {
    return refuse()
  }

  return {
    csrPem,
    sans: sans as string[],
    dcvMethod: dcvMethod as CertificateDcvMethod,
    approverEmail: optionalString(body.approverEmail),
    approverEmails: readApproverEmails(body.approverEmails),
  }
}

/**
 * Reads the body of a certificate reissue, keeping only the fields `ReissueMyCertificateCommand` accepts.
 *
 * @param event - H3 event of the incoming request.
 * @returns The request to forward.
 * @throws H3Error 400 carrying `data.code = BAD_BODY` when the body or a field has the wrong shape.
 */
export const readCertificateRequest = async (event: H3Event): Promise<CertificateRequest> =>
  pickRequest(await readBodyObject(event))

/**
 * Reads the body of a certificate order, keeping only the fields `SubmitMyCertificateCommand` accepts.
 *
 * @param event - H3 event of the incoming request.
 * @returns The order to forward.
 * @throws H3Error 400 carrying `data.code = BAD_BODY` when the body or a field has the wrong shape.
 */
export const readCertificateOrder = async (event: H3Event): Promise<CertificateOrder> => {
  const body = await readBodyObject(event)
  return { ...pickRequest(body), organization: readOrganization(body.organization) }
}
