/**
 * Mount tests for ServiceCertificatePanel: the certificate is shown with its product, names, domain checks and instructions, each
 * command is offered only in the statuses that allow it, renew and cancel ask once, revoke is irreversible and is sent only after
 * the main name is typed, a refusal is shown in the panel's wording, and a service that is no certificate shows nothing.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import ServiceCertificatePanel from '@/components/services/ServiceCertificatePanel.vue'
import { ServiceStatus } from '@/types/service'
import { callOf, json } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { requestsOf, stubRouteTable } from '../../helpers/routes'

/** A certificate as the API reports it; each test overrides what it needs. */
const certificate = (overrides: Record<string, unknown> = {}) => ({
  serviceId: 5,
  status: 'Issued',
  productCode: 'dv-1',
  product: {
    id: 'dv-1', name: 'Domain certificate', validationLevel: 'Domain', coverage: 'Single', maxSans: 1, termsMonths: [12], cost: 9.5, currency: 'USD',
  },
  termMonths: 12,
  commonName: 'example.com',
  sans: ['www.example.com'],
  dcvMethod: 'Http',
  approverEmail: null,
  organizationName: null,
  validationSteps: [],
  hasCertificate: true,
  serialNumber: 'AB12CD',
  notBefore: '2026-01-01T00:00:00Z',
  notAfter: '2027-01-01T00:00:00Z',
  failureCode: null,
  submittedAt: '2026-01-01T00:00:00Z',
  checkedAt: '2026-01-02T00:00:00Z',
  provisioningRef: 'ord-1',
  previousProvisioningRef: null,
  canRevoke: true,
  ...overrides,
})

/**
 * Mounts the panel and lets its first read settle.
 *
 * @param serviceStatus - The service's own status.
 * @returns The mounted panel.
 */
const mountPanel = async (serviceStatus: ServiceStatus = ServiceStatus.Active) => {
  const wrapper = mountWithApp(ServiceCertificatePanel, { props: { serviceId: 5, serviceStatus } })
  await flushPromises()
  return wrapper
}

/** The test id of each command button. */
const BUTTONS = {
  refresh: 'service-certificate-refresh',
  renew: 'service-certificate-renew',
  cancel: 'service-certificate-cancel',
  revoke: 'service-certificate-revoke',
} as const

describe('ServiceCertificatePanel', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('shows the status, product, names, validity and serial of an issued certificate', async () => {
    stubRouteTable({ 'GET /admin/services/5/certificate': () => json(certificate()) })
    const wrapper = await mountPanel()

    expect(wrapper.get('[data-testid="service-certificate-status"]').text()).toBe('Issued')
    expect(wrapper.get('[data-testid="service-certificate-product"]').text()).toBe('Domain certificate')
    expect(wrapper.get('[data-testid="service-certificate-names"]').text()).toBe('example.com, www.example.com')
    expect(wrapper.get('[data-testid="service-certificate-serial"]').text()).toBe('AB12CD')
    expect(wrapper.get('[data-testid="service-certificate-dcv"]').text()).toBe('File on the site')
    expect(wrapper.find('[data-testid="service-certificate-failure"]').exists()).toBe(false)
  })

  it('shows the domain checks with what has to be done to pass each', async () => {
    stubRouteTable({
      'GET /admin/services/5/certificate': () =>
        json(certificate({
          status: 'Validating',
          validationSteps: [
            { name: 'example.com', method: 'Http', status: 'Pending', approverEmail: null, httpUrl: 'http://example.com/.well-known/a.txt', httpContent: 'token-1', cnameHost: null, cnameTarget: null, txtRecordName: null, txtRecordValue: null },
            { name: 'www.example.com', method: 'Cname', status: 'Failed', approverEmail: null, httpUrl: null, httpContent: null, cnameHost: '_v.www.example.com', cnameTarget: 'v.authority.test', txtRecordName: null, txtRecordValue: null },
            { name: 'api.example.com', method: 'DnsTxt', status: 'Pending', approverEmail: null, httpUrl: null, httpContent: null, cnameHost: null, cnameTarget: null, txtRecordName: '_dnsauth.api.example.com', txtRecordValue: 'txt-token-2' },
          ],
        })),
    })
    const wrapper = await mountPanel()

    const steps = wrapper.findAll('[data-testid="service-certificate-step"]')
    expect(steps).toHaveLength(3)
    expect(steps[0]?.text()).toContain('http://example.com/.well-known/a.txt')
    expect(steps[0]?.text()).toContain('token-1')
    expect(steps[1]?.text()).toContain('_v.www.example.com')
    expect(steps[1]?.text()).toContain('v.authority.test')
    expect(steps[2]?.text()).toContain('_dnsauth.api.example.com')
    expect(steps[2]?.text()).toContain('txt-token-2')
  })

  it('does not offer revoke when the authority cannot revoke', async () => {
    stubRouteTable({ 'GET /admin/services/5/certificate': () => json(certificate({ canRevoke: false })) })
    const wrapper = await mountPanel(ServiceStatus.Active)

    expect(wrapper.find(`[data-testid="${BUTTONS.revoke}"]`).exists()).toBe(false)
    expect(wrapper.find(`[data-testid="${BUTTONS.renew}"]`).exists()).toBe(true)
  })

  it.each([
    ['AwaitingConfiguration', ServiceStatus.Active, ['cancel']],
    ['Submitting', ServiceStatus.Active, ['refresh', 'cancel']],
    ['Pending', ServiceStatus.Active, ['refresh', 'cancel']],
    ['Validating', ServiceStatus.Active, ['refresh', 'cancel']],
    ['Issued', ServiceStatus.Active, ['refresh', 'renew', 'revoke']],
    ['Issued', ServiceStatus.Suspended, ['refresh', 'revoke']],
    ['Expired', ServiceStatus.Active, ['refresh', 'renew']],
    ['Rejected', ServiceStatus.Active, []],
    ['Revoked', ServiceStatus.Active, []],
    ['Cancelled', ServiceStatus.Active, []],
  ] as const)('offers the right commands for a %s certificate of a %s service', async (status, serviceStatus, offered) => {
    stubRouteTable({ 'GET /admin/services/5/certificate': () => json(certificate({ status })) })
    const wrapper = await mountPanel(serviceStatus)

    for (const [command, testId] of Object.entries(BUTTONS)) {
      expect(wrapper.find(`[data-testid="${testId}"]`).exists(), `${command} for ${status}`).toBe((offered as readonly string[]).includes(command))
    }
  })

  it('says the order waits for the client while it awaits the certificate request', async () => {
    stubRouteTable({ 'GET /admin/services/5/certificate': () => json(certificate({ status: 'AwaitingConfiguration', commonName: null, sans: [] })) })
    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-certificate-awaiting"]').exists()).toBe(true)
  })

  it('reads the status again on request', async () => {
    const mock = stubRouteTable({
      'GET /admin/services/5/certificate': () => json(certificate()),
      'POST /admin/services/5/certificate/refresh': () => json(certificate({ checkedAt: '2026-02-01T00:00:00Z' })),
    })
    const wrapper = await mountPanel()

    await wrapper.get(`[data-testid="${BUTTONS.refresh}"]`).trigger('click')
    await flushPromises()

    expect(requestsOf(mock)).toEqual(['GET /admin/services/5/certificate', 'POST /admin/services/5/certificate/refresh'])
  })

  it('asks before renewing and sends nothing until the operator confirms', async () => {
    const mock = stubRouteTable({
      'GET /admin/services/5/certificate': () => json(certificate()),
      'POST /admin/services/5/certificate/renew': () => json(certificate({ status: 'AwaitingConfiguration' })),
    })
    const wrapper = await mountPanel()

    await wrapper.get(`[data-testid="${BUTTONS.renew}"]`).trigger('click')
    expect(requestsOf(mock)).toEqual(['GET /admin/services/5/certificate'])
    expect(wrapper.find('[data-testid="service-certificate-confirm-dialog"]').exists()).toBe(true)
  })

  it('does not send the revocation until the main name is typed', async () => {
    const mock = stubRouteTable({ 'GET /admin/services/5/certificate': () => json(certificate()) })
    const wrapper = await mountPanel()

    await wrapper.get(`[data-testid="${BUTTONS.revoke}"]`).trigger('click')
    expect(wrapper.get('[data-testid="service-certificate-revoke-warning"]').text()).toContain('cannot be undone')
    const confirm = wrapper.get('[data-testid="service-certificate-revoke-confirm"]')
    expect(confirm.attributes('disabled')).toBeDefined()

    await wrapper.get('[data-testid="service-certificate-revoke-input"]').setValue('other.example')
    expect(confirm.attributes('disabled')).toBeDefined()
    await confirm.trigger('click')
    await flushPromises()

    expect(requestsOf(mock)).toEqual(['GET /admin/services/5/certificate'])
  })

  it('revokes with the confirmation once the main name is typed, closes the dialog and tells the page', async () => {
    const mock = stubRouteTable({
      'GET /admin/services/5/certificate': () => json(certificate()),
      'POST /admin/services/5/certificate/revoke': () => json(certificate({ status: 'Revoked' })),
    })
    const wrapper = await mountPanel()

    await wrapper.get(`[data-testid="${BUTTONS.revoke}"]`).trigger('click')
    await wrapper.get('[data-testid="service-certificate-revoke-input"]').setValue('Example.com')
    await wrapper.get('[data-testid="service-certificate-revoke-confirm"]').trigger('click')
    await flushPromises()

    expect(callOf(mock, 1)).toMatchObject({ method: 'POST', url: '/api/admin/services/5/certificate/revoke', body: { confirm: true } })
    expect(wrapper.find('[data-testid="service-certificate-revoke-dialog"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="service-certificate-status"]').text()).toBe('Revoked')
    expect(wrapper.emitted('changed')).toHaveLength(1)
  })

  it('shows nothing for a service that is no certificate', async () => {
    stubRouteTable({
      'GET /admin/services/5/certificate': () =>
        json({ type: 'SERVICE_NOT_CERTIFICATE', title: 'Refused', status: 409, detail: 'Not a certificate.' }, 409),
    })
    const wrapper = await mountPanel()

    expect(wrapper.find('[data-testid="service-certificate-panel"]').exists()).toBe(false)
  })
})
