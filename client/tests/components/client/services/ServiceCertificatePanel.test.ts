/**
 * Unit tests for ServiceCertificatePanel: the panel draws nothing for a service that is not a certificate, shows the
 * status, product, names, validity and serial of an issued certificate, the validation steps with what to do for each
 * proof, the progress note and reload of a certificate in flight, the order form while it awaits configuration, the
 * downloads and the reissue form once issued, and the refusals of the API.
 *
 * The real composables and transport run against a stub server playing the BFF; the assertions are on the requests
 * that reached it.
 *
 * @module tests/components/client/services/ServiceCertificatePanel.test
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceCertificatePanel from '~/components/client/services/ServiceCertificatePanel.vue'
import { captureDownloads } from '~/tests/helpers/captureDownloads'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import { bodyOf } from '~/tests/helpers/requestBody'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import {
  CertificateCoverage,
  CertificateDcvMethod,
  CertificateStatus,
  CertificateStepStatus,
  CertificateValidationLevel
} from '~/types/servicecertificate'
import type { ServiceCertificate } from '~/types/servicecertificate'

/** The BFF path of the certificate of service 6. */
const CERTIFICATE_PATH = '/api/portal/client/services/6/certificate'

/** The BFF path of the reissue of service 6. */
const REISSUE_PATH = '/api/portal/client/services/6/certificate/reissue'

/** The BFF path of the issued files of service 6. */
const DOWNLOAD_PATH = '/api/portal/client/services/6/certificate/download'

/** A pasted CSR. */
const CSR = '-----BEGIN CERTIFICATE REQUEST-----\nMIIB\n-----END CERTIFICATE REQUEST-----'

/**
 * A certificate as the backend reports it.
 *
 * @param overrides - Fields to set.
 * @returns The certificate.
 */
const certificate = (overrides: Partial<ServiceCertificate> = {}): ServiceCertificate => ({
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
  checkedAt: null,
  ...overrides
})

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test; a test changes them before it mounts. */
let table: StubRouteTable

/**
 * Mounts the panel and waits until what it reads has settled.
 *
 * @returns The mounted panel.
 */
const mountPanel = async (): Promise<ReturnType<typeof mountClient>> => {
  const wrapper = mountClient(ServiceCertificatePanel, { props: { service: makeClientService({ id: 6 }) } })
  await waitUntil(() => expect(requestsTo(stub.requests, CERTIFICATE_PATH).length).toBeGreaterThanOrEqual(1))
  await wrapper.vm.$nextTick()
  await new Promise((resolve) => setTimeout(resolve, 20))
  return wrapper
}

/**
 * Whether the panel shows an element.
 *
 * @param wrapper - The mounted panel.
 * @param testid - The element's test id.
 * @returns True when it is in the panel.
 */
const has = (wrapper: ReturnType<typeof mountClient>, testid: string): boolean => wrapper.find(`[data-testid="${testid}"]`).exists()

beforeEach(async () => {
  table = { [`GET ${CERTIFICATE_PATH}`]: { body: certificate() } }
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  vi.restoreAllMocks()
  await stub.close()
})

describe('ServiceCertificatePanel', () => {
  it('draws nothing for a service that is not a certificate', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { status: 409, body: { type: 'SERVICE_NOT_CERTIFICATE', detail: 'Not a certificate.' } }

    const wrapper = await mountPanel()

    expect(has(wrapper, 'service-certificate')).toBe(false)
    expect(wrapper.text()).not.toContain('Not a certificate.')
  })

  it('shows the API sentence and a retry when the certificate cannot be read', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { status: 502, body: { type: 'SERVICE_CERTIFICATE_UPSTREAM_FAILED', detail: 'The issuer is down.' } }

    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-certificate-load-error"]').text()).toContain('The issuer is down.')
    expect(has(wrapper, 'service-certificate-retry')).toBe(true)
  })

  it('shows the status, product, names, validity and serial of an issued certificate', async () => {
    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-certificate-status"]').text()).toContain('client.services.certificate.status.Issued')
    expect(wrapper.find('[data-testid="service-certificate-product"]').text()).toContain('Standard TLS')
    expect(wrapper.find('[data-testid="service-certificate-level"]').text()).toContain('client.services.certificate.level.Domain')
    expect(wrapper.find('[data-testid="service-certificate-coverage"]').text()).toContain('client.services.certificate.coverage.MultiDomain')
    expect(wrapper.find('[data-testid="service-certificate-common-name"]').text()).toContain('example.com')
    expect(wrapper.find('[data-testid="service-certificate-sans-list"]').text()).toContain('www.example.com')
    expect(has(wrapper, 'service-certificate-not-before')).toBe(true)
    expect(has(wrapper, 'service-certificate-not-after')).toBe(true)
    expect(wrapper.find('[data-testid="service-certificate-serial"]').text()).toContain('AB:CD:01')
  })

  it('shows the failure of an order', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { body: certificate({ status: CertificateStatus.Rejected, hasCertificate: false, failureCode: 'REJECTED_BY_ISSUER' }) }

    const wrapper = await mountPanel()

    expect(has(wrapper, 'service-certificate-failure')).toBe(true)
    expect(wrapper.find('[data-testid="service-certificate-failure"]').text()).toContain('client.services.certificate.failure')
    expect(has(wrapper, 'service-certificate-failure-code')).toBe(false)
    expect(has(wrapper, 'service-certificate-download')).toBe(false)
  })

  it('explains a known refusal with its own sentence and names the code', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { body: certificate({ status: CertificateStatus.AwaitingConfiguration, hasCertificate: false, failureCode: 'PANEL_CSR_INVALID' }) }

    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-certificate-failure"]').text()).toContain('client.services.certificate.failureCodes.PANEL_CSR_INVALID')
    expect(wrapper.find('[data-testid="service-certificate-failure-code"]').text()).toContain('client.services.certificate.failureReference')
  })

  it('asks for a new CSR to renew when a paid renewal awaits it, keeping the issued certificate', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { body: certificate({ status: CertificateStatus.AwaitingConfiguration, hasCertificate: true }) }

    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-certificate-order"]').text()).toContain('client.services.certificate.form.renewTitle')
    expect(wrapper.find('[data-testid="service-certificate-order"]').text()).not.toContain('client.services.certificate.form.orderTitle')
  })

  it('shows progress and a reload button while the order is in flight, and reads again on reload', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { body: certificate({ status: CertificateStatus.Validating, hasCertificate: false, notBefore: null, notAfter: null }) }
    const wrapper = await mountPanel()

    expect(has(wrapper, 'service-certificate-progress')).toBe(true)
    expect(has(wrapper, 'service-certificate-order')).toBe(false)

    await wrapper.find('[data-testid="service-certificate-reload"]').trigger('click')

    await waitUntil(() => expect(requestsTo(stub.requests, CERTIFICATE_PATH)).toHaveLength(2))
  })

  it('shows what to do for each proof of control', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = {
      body: certificate({
        status: CertificateStatus.Validating,
        hasCertificate: false,
        validationSteps: [
          { name: 'example.com', method: CertificateDcvMethod.Email, status: CertificateStepStatus.Pending, approverEmail: 'admin@example.com', httpUrl: null, httpContent: null, cnameHost: null, cnameTarget: null, txtRecordName: null, txtRecordValue: null },
          { name: 'www.example.com', method: CertificateDcvMethod.Http, status: CertificateStepStatus.Passed, approverEmail: null, httpUrl: 'http://www.example.com/.well-known/pki-validation/x.txt', httpContent: 'token-123', cnameHost: null, cnameTarget: null, txtRecordName: null, txtRecordValue: null },
          { name: 'shop.example.com', method: CertificateDcvMethod.Cname, status: CertificateStepStatus.Failed, approverEmail: null, httpUrl: null, httpContent: null, cnameHost: '_dv.shop.example.com', cnameTarget: 'dv.example.net', txtRecordName: null, txtRecordValue: null },
          { name: 'mail.example.com', method: CertificateDcvMethod.DnsTxt, status: CertificateStepStatus.Pending, approverEmail: null, httpUrl: null, httpContent: null, cnameHost: null, cnameTarget: null, txtRecordName: '_dnsauth.mail.example.com', txtRecordValue: 'txt-token-1' }
        ]
      })
    }

    const wrapper = await mountPanel()

    expect(wrapper.findAll('[data-testid="service-certificate-step"]')).toHaveLength(4)
    expect(wrapper.find('[data-testid="service-certificate-step-email"]').text()).toContain('client.services.certificate.steps.email')
    expect(wrapper.find('[data-testid="service-certificate-httpUrl"]').text()).toContain('/.well-known/pki-validation/x.txt')
    expect(wrapper.find('[data-testid="service-certificate-httpContent"]').text()).toContain('token-123')
    expect(has(wrapper, 'service-certificate-copy-httpContent')).toBe(true)
    expect(wrapper.find('[data-testid="service-certificate-cnameHost"]').text()).toContain('_dv.shop.example.com')
    expect(wrapper.find('[data-testid="service-certificate-cnameTarget"]').text()).toContain('dv.example.net')
    expect(has(wrapper, 'service-certificate-copy-cnameTarget')).toBe(true)
    expect(wrapper.find('[data-testid="service-certificate-txtRecordName"]').text()).toContain('_dnsauth.mail.example.com')
    expect(wrapper.find('[data-testid="service-certificate-txtRecordValue"]').text()).toContain('txt-token-1')
    expect(has(wrapper, 'service-certificate-copy-txtRecordValue')).toBe(true)
  })

  it('shows the order form, and no downloads, while the certificate awaits its configuration', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { body: certificate({ status: CertificateStatus.AwaitingConfiguration, hasCertificate: false, commonName: null, sans: [], notBefore: null, notAfter: null, serialNumber: null }) }

    const wrapper = await mountPanel()

    expect(has(wrapper, 'service-certificate-order')).toBe(true)
    expect(has(wrapper, 'service-certificate-download')).toBe(false)
    expect(has(wrapper, 'service-certificate-reissue')).toBe(false)
  })

  it('offers the three downloads and a reissue form once issued', async () => {
    const wrapper = await mountPanel()

    expect(has(wrapper, 'service-certificate-download-leaf')).toBe(true)
    expect(has(wrapper, 'service-certificate-download-chain')).toBe(true)
    expect(has(wrapper, 'service-certificate-download-full')).toBe(true)
    expect(has(wrapper, 'service-certificate-reissue-form')).toBe(true)
    expect(has(wrapper, 'service-certificate-order')).toBe(false)
  })

  it('keeps the downloads and shows the reissue in progress, without a second reissue form, while a reissue runs', async () => {
    table[`GET ${CERTIFICATE_PATH}`] = { body: certificate({ status: CertificateStatus.Reissuing }) }
    const wrapper = await mountPanel()

    expect(has(wrapper, 'service-certificate-progress')).toBe(true)
    expect(wrapper.find('[data-testid="service-certificate-progress"]').text()).toContain('progress.Reissuing')
    expect(has(wrapper, 'service-certificate-download-leaf')).toBe(true)
    expect(has(wrapper, 'service-certificate-not-after')).toBe(true)
    expect(has(wrapper, 'service-certificate-reissue')).toBe(false)
    expect(has(wrapper, 'service-certificate-reissue-form')).toBe(false)
  })

  it('saves the leaf, the chain and both together under their file names', async () => {
    table[`GET ${DOWNLOAD_PATH}`] = { body: { certificatePem: 'LEAF', chainPem: 'CHAIN', serialNumber: 'AB', notBefore: '2030-01-01T00:00:00Z', notAfter: '2031-01-01T00:00:00Z' } }
    const saved = captureDownloads()
    const wrapper = await mountPanel()

    await wrapper.find('[data-testid="service-certificate-download-leaf"]').trigger('click')
    await waitUntil(() => expect(saved).toHaveLength(1))
    await wrapper.find('[data-testid="service-certificate-download-chain"]').trigger('click')
    await waitUntil(() => expect(saved).toHaveLength(2))
    await wrapper.find('[data-testid="service-certificate-download-full"]').trigger('click')
    await waitUntil(() => expect(saved).toHaveLength(3))

    expect(saved.map(file => file.fileName)).toEqual(['certificate.crt', 'ca-bundle.crt', 'fullchain.pem'])
    expect(await saved[0]?.blob.text()).toBe('LEAF')
    expect(await saved[1]?.blob.text()).toBe('CHAIN')
    expect(await saved[2]?.blob.text()).toBe('LEAF\nCHAIN\n')
  })

  it('shows the API sentence when the files cannot be downloaded', async () => {
    table[`GET ${DOWNLOAD_PATH}`] = { status: 409, body: { type: 'CERTIFICATE_NOT_ISSUED', detail: 'Nothing is issued yet.' } }
    const wrapper = await mountPanel()

    await wrapper.find('[data-testid="service-certificate-download-leaf"]').trigger('click')

    await waitUntil(() => expect(has(wrapper, 'service-certificate-download-error')).toBe(true))
    expect(wrapper.find('[data-testid="service-certificate-download-error"]').text()).toContain('Nothing is issued yet.')
  })

  it('posts a reissue without an organisation and shows the certificate the backend answers with', async () => {
    table[`POST ${REISSUE_PATH}`] = { body: certificate({ status: CertificateStatus.Validating, hasCertificate: false }) }
    const wrapper = await mountPanel()

    await wrapper.find('[data-testid="service-certificate-csr"]').setValue(CSR)
    await wrapper.find('[data-testid="service-certificate-approver"]').setValue('admin@example.com')
    await wrapper.find('[data-testid="service-certificate-reissue-form"]').trigger('submit')

    await waitUntil(() => expect(requestsTo(stub.requests, REISSUE_PATH)).toHaveLength(1))
    expect(bodyOf(requestsTo(stub.requests, REISSUE_PATH)[0])).toEqual({
      csrPem: CSR,
      sans: [],
      dcvMethod: 'Email',
      approverEmail: 'admin@example.com',
      approverEmails: null
    })
    await waitUntil(() => expect(has(wrapper, 'service-certificate-progress')).toBe(true))
    expect(has(wrapper, 'service-certificate-submitted')).toBe(true)
  })

  it('sends nothing when a private key is pasted', async () => {
    const wrapper = await mountPanel()

    await wrapper.find('[data-testid="service-certificate-csr"]').setValue('-----BEGIN PRIVATE KEY-----\nx\n-----END PRIVATE KEY-----')
    await wrapper.find('[data-testid="service-certificate-approver"]').setValue('admin@example.com')
    await wrapper.find('[data-testid="service-certificate-reissue-form"]').trigger('submit')

    expect(requestsTo(stub.requests, REISSUE_PATH)).toHaveLength(0)
    expect(has(wrapper, 'ui-form-error')).toBe(true)
  })

  it('shows the API sentence when a reissue is refused and keeps the certificate', async () => {
    table[`POST ${REISSUE_PATH}`] = { status: 400, body: { type: 'CERTIFICATE_CSR_KEY_WEAK', detail: 'The key is too short.' } }
    const wrapper = await mountPanel()

    await wrapper.find('[data-testid="service-certificate-csr"]').setValue(CSR)
    await wrapper.find('[data-testid="service-certificate-approver"]').setValue('admin@example.com')
    await wrapper.find('[data-testid="service-certificate-reissue-form"]').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="ui-form-error"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('The key is too short.')
    expect(wrapper.find('[data-testid="service-certificate-status"]').text()).toContain('client.services.certificate.status.Issued')
  })
})
