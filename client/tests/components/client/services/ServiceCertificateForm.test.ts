/**
 * Unit tests for ServiceCertificateForm: a private key is refused in the browser and never emitted, the file proof is
 * not offered once a name is a wildcard or the product is a wildcard one, the organisation fields appear only for an
 * Organization or Extended product, the limit of additional names, and the order the form hands over.
 *
 * @module tests/components/client/services/ServiceCertificateForm.test
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceCertificateForm from '~/components/client/services/ServiceCertificateForm.vue'
import { CertificateCoverage, CertificateValidationLevel } from '~/types/servicecertificate'
import type { CertificateProduct } from '~/types/servicecertificate'

/** A pasted CSR. */
const CSR = '-----BEGIN CERTIFICATE REQUEST-----\nMIIB\n-----END CERTIFICATE REQUEST-----'

/** A pasted private key, which must never be sent. */
const PRIVATE_KEY = '-----BEGIN PRIVATE KEY-----\nNOT-A-REAL-KEY\n-----END PRIVATE KEY-----'

/**
 * A certificate product.
 *
 * @param overrides - Fields to set.
 * @returns The product.
 */
const product = (overrides: Partial<CertificateProduct> = {}): CertificateProduct => ({
  id: 'p-1',
  name: 'Standard',
  validationLevel: CertificateValidationLevel.Domain,
  coverage: CertificateCoverage.MultiDomain,
  maxSans: 3,
  termsMonths: [12],
  cost: 10,
  currency: 'USD',
  ...overrides
})

/**
 * Mounts the form.
 *
 * @param props - Props to set.
 * @returns The mounted form.
 */
const mountForm = (props: Record<string, unknown> = {}): ReturnType<typeof mountClient> =>
  mountClient(ServiceCertificateForm, { props: { mode: 'order', product: product(), ...props } })

/**
 * Whether the form shows an element.
 *
 * @param wrapper - The mounted form.
 * @param testid - The element's test id.
 * @returns True when it is in the form.
 */
const has = (wrapper: ReturnType<typeof mountClient>, testid: string): boolean => wrapper.find(`[data-testid="${testid}"]`).exists()

/**
 * Fills a field.
 *
 * @param wrapper - The mounted form.
 * @param testid - The field's test id.
 * @param value - What to type.
 * @returns Resolves once the value is in.
 */
const type = (wrapper: ReturnType<typeof mountClient>, testid: string, value: string): Promise<void> =>
  wrapper.find(`[data-testid="${testid}"]`).setValue(value)

/**
 * Presses the submit button.
 *
 * @param wrapper - The mounted form.
 * @returns Resolves once the press is handled.
 */
const submit = async (wrapper: ReturnType<typeof mountClient>): Promise<void> => {
  await wrapper.find('[data-testid="service-certificate-order-form"]').trigger('submit')
}

/**
 * Opens the proof-of-control select.
 *
 * @param wrapper - The mounted form.
 * @returns Resolves once the list is open.
 */
const openDcv = async (wrapper: ReturnType<typeof mountClient>): Promise<void> => {
  await wrapper.find('[data-testid="service-certificate-dcv"]').trigger('click')
}

describe('ServiceCertificateForm', () => {
  it('refuses a pasted private key and emits nothing', async () => {
    const wrapper = mountForm()

    await type(wrapper, 'service-certificate-csr', PRIVATE_KEY)
    await type(wrapper, 'service-certificate-approver', 'admin@example.com')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('client.services.certificate.localError.privateKey')
  })

  it('refuses a private key hidden after a CSR', async () => {
    const wrapper = mountForm()

    await type(wrapper, 'service-certificate-csr', `${CSR}\n${PRIVATE_KEY}`)
    await type(wrapper, 'service-certificate-approver', 'admin@example.com')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
  })

  it('offers the file proof for plain names', async () => {
    const wrapper = mountForm()

    await openDcv(wrapper)

    expect(has(wrapper, 'ui-select-option-Http')).toBe(true)
    expect(has(wrapper, 'service-certificate-http-unavailable')).toBe(false)
  })

  it('does not offer the file proof once a name is a wildcard', async () => {
    const wrapper = mountForm()

    await type(wrapper, 'service-certificate-sans', '*.example.com')
    await openDcv(wrapper)

    expect(has(wrapper, 'ui-select-option-Http')).toBe(false)
    expect(has(wrapper, 'ui-select-option-Email')).toBe(true)
    expect(has(wrapper, 'ui-select-option-Cname')).toBe(true)
    expect(has(wrapper, 'service-certificate-http-unavailable')).toBe(true)
  })

  it('does not offer the file proof for a wildcard product', async () => {
    const wrapper = mountForm({ product: product({ coverage: CertificateCoverage.Wildcard }) })

    await openDcv(wrapper)

    expect(has(wrapper, 'ui-select-option-Http')).toBe(false)
  })

  it('shows the organisation fields only for an Organization or Extended product', () => {
    expect(has(mountForm(), 'service-certificate-organization')).toBe(false)
    expect(has(mountForm({ product: product({ validationLevel: CertificateValidationLevel.Organization }) }), 'service-certificate-organization')).toBe(true)
    expect(has(mountForm({ product: product({ validationLevel: CertificateValidationLevel.Extended }) }), 'service-certificate-organization')).toBe(true)
  })

  it('never shows the organisation fields on a reissue', () => {
    const wrapper = mountForm({ mode: 'reissue', product: product({ validationLevel: CertificateValidationLevel.Extended }) })

    expect(has(wrapper, 'service-certificate-organization')).toBe(false)
  })

  it('refuses more additional names than the product allows', async () => {
    const wrapper = mountForm({ product: product({ maxSans: 1 }) })

    await type(wrapper, 'service-certificate-csr', CSR)
    await type(wrapper, 'service-certificate-sans', 'a.example.com\nb.example.com')
    await type(wrapper, 'service-certificate-approver', 'admin@example.com')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('tooManyNames')
  })

  it('hides the field for additional names when the product takes none', () => {
    expect(has(mountForm({ product: product({ maxSans: 0 }) }), 'service-certificate-sans')).toBe(false)
  })

  it('asks for the approver address for the e-mail proof', async () => {
    const wrapper = mountForm()

    await type(wrapper, 'service-certificate-csr', CSR)
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('approverRequired')
  })

  it('refuses an organisation that is not filled in', async () => {
    const wrapper = mountForm({ product: product({ validationLevel: CertificateValidationLevel.Organization }) })

    await type(wrapper, 'service-certificate-csr', CSR)
    await type(wrapper, 'service-certificate-approver', 'admin@example.com')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('organizationRequired')
  })

  it('emits the order with the names, the proof and the organisation', async () => {
    const wrapper = mountForm({ product: product({ validationLevel: CertificateValidationLevel.Organization }) })

    await type(wrapper, 'service-certificate-csr', `  ${CSR}  `)
    await type(wrapper, 'service-certificate-sans', 'www.example.com\nshop.example.com')
    await type(wrapper, 'service-certificate-approver', 'admin@example.com')
    await type(wrapper, 'service-certificate-org-name', 'Example GmbH')
    await type(wrapper, 'service-certificate-org-address', 'Main Street 1')
    await type(wrapper, 'service-certificate-org-city', 'Berlin')
    await type(wrapper, 'service-certificate-org-country', 'de')
    await type(wrapper, 'service-certificate-org-phone', '+4930123456')
    await type(wrapper, 'service-certificate-org-division', 'IT')
    await type(wrapper, 'service-certificate-org-given-name', 'Ada')
    await type(wrapper, 'service-certificate-org-family-name', 'Example')
    await type(wrapper, 'service-certificate-org-contact-email', 'ada@example.com')
    await type(wrapper, 'service-certificate-org-contact-phone', '+4930123457')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toEqual([[{
      csrPem: CSR,
      sans: ['www.example.com', 'shop.example.com'],
      dcvMethod: 'Email',
      approverEmail: 'admin@example.com',
      approverEmails: null,
      organization: {
        organizationName: 'Example GmbH',
        addressLine: 'Main Street 1',
        city: 'Berlin',
        region: null,
        postalCode: null,
        countryCode: 'DE',
        phone: '+4930123456',
        contactName: 'Ada Example',
        givenName: 'Ada',
        familyName: 'Example',
        organizationDivision: 'IT',
        contactEmail: 'ada@example.com',
        contactPhone: '+4930123457'
      }
    }]])
  })

  it('offers the DNS TXT proof', async () => {
    const wrapper = mountForm()

    await openDcv(wrapper)

    expect(has(wrapper, 'ui-select-option-DnsTxt')).toBe(true)
  })

  it('sends an approver per additional name, leaving out the names left empty', async () => {
    const wrapper = mountForm()

    await type(wrapper, 'service-certificate-csr', CSR)
    await type(wrapper, 'service-certificate-sans', 'www.example.com\nshop.example.org')
    await type(wrapper, 'service-certificate-approver', 'admin@example.com')
    await type(wrapper, 'service-certificate-approver-shop.example.org', ' admin@example.org ')
    await submit(wrapper)

    expect(wrapper.emitted('submit')?.[0]?.[0]).toMatchObject({
      approverEmail: 'admin@example.com',
      approverEmails: { 'shop.example.org': 'admin@example.org' }
    })
  })

  it('asks for an approver per name only with the e-mail proof and additional names', async () => {
    const wrapper = mountForm()

    expect(has(wrapper, 'service-certificate-approvers')).toBe(false)
    await type(wrapper, 'service-certificate-sans', 'www.example.com')
    expect(has(wrapper, 'service-certificate-approvers')).toBe(true)
  })

  it('refuses an organisation without the given and the family name of the contact', async () => {
    const wrapper = mountForm({ product: product({ validationLevel: CertificateValidationLevel.Organization }) })

    await type(wrapper, 'service-certificate-csr', CSR)
    await type(wrapper, 'service-certificate-approver', 'admin@example.com')
    await type(wrapper, 'service-certificate-org-name', 'Example GmbH')
    await type(wrapper, 'service-certificate-org-address', 'Main Street 1')
    await type(wrapper, 'service-certificate-org-city', 'Berlin')
    await type(wrapper, 'service-certificate-org-country', 'DE')
    await type(wrapper, 'service-certificate-org-phone', '+4930123456')
    await type(wrapper, 'service-certificate-org-given-name', 'Ada')
    await type(wrapper, 'service-certificate-org-contact-email', 'ada@example.com')
    await type(wrapper, 'service-certificate-org-contact-phone', '+4930123457')
    await submit(wrapper)

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('organizationRequired')
  })

  it('shows the sentence the API refused with', () => {
    const wrapper = mountForm({ error: 'The CSR is not valid.' })

    expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('The CSR is not valid.')
  })
})
