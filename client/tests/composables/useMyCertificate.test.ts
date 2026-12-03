/**
 * Tests for `composables/useMyCertificate.ts`: the read of the certificate, the order and reissue with their in-flight
 * flag, the downloads, and the API sentence kept for every refusal.
 *
 * Nothing of our own is replaced: the real API composable and transport run against a stub server playing the BFF.
 *
 * @module tests/composables/useMyCertificate.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { effectScope } from 'vue'
import type { EffectScope } from 'vue'
import { useMyCertificate } from '~/composables/useMyCertificate'
import { ActionOutcome } from '~/types/actionoutcome'
import {
  CertificateCoverage,
  CertificateDcvMethod,
  CertificateStatus,
  CertificateValidationLevel
} from '~/types/servicecertificate'
import type { CertificateRequest, ServiceCertificate } from '~/types/servicecertificate'
import { CertificateFile } from '~/utils/certificate'
import { captureDownloads } from '~/tests/helpers/captureDownloads'
import { bodyOf } from '~/tests/helpers/requestBody'
import { heldReply, requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'

/** The BFF path of the certificate of service 6. */
const CERTIFICATE_PATH = '/api/portal/client/services/6/certificate'

/** The BFF path of the reissue of service 6. */
const REISSUE_PATH = '/api/portal/client/services/6/certificate/reissue'

/** The BFF path of the issued files of service 6. */
const DOWNLOAD_PATH = '/api/portal/client/services/6/certificate/download'

/** An issued certificate. */
const CERTIFICATE: ServiceCertificate = {
  serviceId: 6,
  status: CertificateStatus.Issued,
  productCode: 'dv-single',
  product: {
    id: 'p-1',
    name: 'Standard TLS',
    validationLevel: CertificateValidationLevel.Domain,
    coverage: CertificateCoverage.MultiDomain,
    maxSans: 3,
    termsMonths: [12],
    cost: 10,
    currency: 'USD'
  },
  termMonths: 12,
  commonName: 'example.com',
  sans: ['www.example.com'],
  dcvMethod: CertificateDcvMethod.Email,
  approverEmail: 'admin@example.com',
  organizationName: null,
  validationSteps: [],
  hasCertificate: true,
  serialNumber: 'AB:CD:01',
  notBefore: '2030-01-01T00:00:00Z',
  notAfter: '2031-01-01T00:00:00Z',
  failureCode: null,
  submittedAt: '2030-01-01T00:00:00Z',
  checkedAt: null
}

/** A reissue request. */
const REQUEST: CertificateRequest = { csrPem: 'CSR', sans: ['www.example.com'], dcvMethod: CertificateDcvMethod.Http, approverEmail: null, approverEmails: null }

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

/** The scope the composable runs in, as a component's setup would give it. */
let scope: EffectScope

/**
 * Creates the composable inside its own scope.
 *
 * @returns What the composable returns.
 */
const create = (): ReturnType<typeof useMyCertificate> => scope.run(() => useMyCertificate('6'))!

beforeEach(async () => {
  table = { [`GET ${CERTIFICATE_PATH}`]: { body: CERTIFICATE } }
  stub = await startTransport(routeTable(table))
  scope = effectScope()
})

afterEach(async () => {
  vi.restoreAllMocks()
  scope.stop()
  await stub.close()
})

describe('useMyCertificate load', () => {
  it('reads the certificate of the service', async () => {
    const mine = create()

    await mine.load()

    expect(mine.certificate.value).toEqual(CERTIFICATE)
    expect(mine.loadError.value).toBe('')
    expect(mine.notCertificate.value).toBe(false)
    expect(mine.loading.value).toBe(false)
  })

  it('says the service is no certificate when the API says so, with no error sentence', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { status: 409, body: { type: 'SERVICE_NOT_CERTIFICATE', detail: 'Not a certificate.' } }
    const mine = create()

    await mine.load()

    expect(mine.notCertificate.value).toBe(true)
    expect(mine.loadError.value).toBe('')
    expect(mine.certificate.value).toBeNull()
  })

  it('keeps the API sentence when the certificate cannot be read', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { status: 502, body: { type: 'SERVICE_CERTIFICATE_UPSTREAM_FAILED', detail: 'The issuer is down.' } }
    const mine = create()

    await mine.load()

    expect(mine.loadError.value).toBe('The issuer is down.')
    expect(mine.notCertificate.value).toBe(false)
  })

  it('drops an answer that arrives after its scope has ended', async () => {
    const held = heldReply()
    table[`GET ${CERTIFICATE_PATH}`] = held.reply
    const mine = create()

    const reading = mine.load()
    await waitUntil(() => expect(held.waiting()).toBe(1))
    scope.stop()
    held.release({ body: CERTIFICATE })
    await reading

    expect(mine.certificate.value).toBeNull()
  })
})

describe('useMyCertificate order and reissue', () => {
  it('posts the reissue and keeps the certificate the backend answers with', async () => {
    table[`POST ${REISSUE_PATH}`] = { body: { ...CERTIFICATE, status: CertificateStatus.Reissuing } }
    const mine = create()

    const outcome = await mine.reissue(REQUEST)

    expect(outcome).toBe(ActionOutcome.Succeeded)
    expect(bodyOf(requestsTo(stub.requests, REISSUE_PATH)[0])).toEqual(REQUEST)
    expect(mine.certificate.value?.status).toBe(CertificateStatus.Reissuing)
    expect(mine.submitting.value).toBe(false)
  })

  it('posts the order, organisation included', async () => {
    table[`POST ${CERTIFICATE_PATH}`] = { body: { ...CERTIFICATE, status: CertificateStatus.Pending } }
    const mine = create()

    const outcome = await mine.order({ ...REQUEST, organization: null })

    expect(outcome).toBe(ActionOutcome.Succeeded)
    expect(bodyOf(requestsTo(stub.requests, CERTIFICATE_PATH).find(request => request.method === 'POST'))).toEqual({ ...REQUEST, organization: null })
    expect(mine.certificate.value?.status).toBe(CertificateStatus.Pending)
  })

  it('keeps the API sentence of a refused change and the certificate it had', async () => {
    table[`POST ${REISSUE_PATH}`] = { status: 422, body: { type: 'PANEL_CSR_INVALID', detail: 'The CSR is not valid.' } }
    const mine = create()
    await mine.load()

    const outcome = await mine.reissue(REQUEST)

    expect(outcome).toBe(ActionOutcome.Failed)
    expect(mine.submitError.value).toBe('The CSR is not valid.')
    expect(mine.certificate.value).toEqual(CERTIFICATE)
  })

  it('runs one change at a time', async () => {
    const held = heldReply()
    table[`POST ${REISSUE_PATH}`] = held.reply
    const mine = create()

    const first = mine.reissue(REQUEST)
    await waitUntil(() => expect(held.waiting()).toBe(1))
    const second = await mine.reissue(REQUEST)
    held.release({ body: CERTIFICATE })

    expect(second).toBe(ActionOutcome.Failed)
    expect(await first).toBe(ActionOutcome.Succeeded)
    expect(requestsTo(stub.requests, REISSUE_PATH)).toHaveLength(1)
  })
})

describe('useMyCertificate download', () => {
  it('saves the leaf, the chain and both together under their file names', async () => {
    table[`GET ${DOWNLOAD_PATH}`] = { body: { certificatePem: 'LEAF', chainPem: 'CHAIN', serialNumber: 'AB', notBefore: '2030-01-01T00:00:00Z', notAfter: '2031-01-01T00:00:00Z' } }
    const saved = captureDownloads()
    const mine = create()

    expect(await mine.download(CertificateFile.Leaf)).toBe(ActionOutcome.Succeeded)
    expect(await mine.download(CertificateFile.Chain)).toBe(ActionOutcome.Succeeded)
    expect(await mine.download(CertificateFile.Full)).toBe(ActionOutcome.Succeeded)

    expect(saved.map(file => file.fileName)).toEqual(['certificate.crt', 'ca-bundle.crt', 'fullchain.pem'])
    expect(await saved[0]?.blob.text()).toBe('LEAF')
    expect(await saved[2]?.blob.text()).toBe('LEAF\nCHAIN\n')
    expect(mine.downloading.value).toBe(false)
  })

  it('keeps the API sentence and saves nothing when the files cannot be read', async () => {
    table[`GET ${DOWNLOAD_PATH}`] = { status: 409, body: { type: 'CERTIFICATE_NOT_ISSUED', detail: 'Nothing is issued yet.' } }
    const saved = captureDownloads()
    const mine = create()

    const outcome = await mine.download(CertificateFile.Leaf)

    expect(outcome).toBe(ActionOutcome.Failed)
    expect(mine.downloadError.value).toBe('Nothing is issued yet.')
    expect(saved).toHaveLength(0)
  })
})
