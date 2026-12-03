/**
 * The certificate panel of a certificate service: it is absent for any other service, the order form asks for the CSR
 * (a private key is refused in the browser and never sent) and, for an organization-validated product, the
 * organization; a sent order shows the validation steps; an issued certificate offers its files as downloads and a
 * reissue form; the API refusal is shown as the API wrote it; and the panel fits a phone screen.
 */
import { expect, test } from './support/test'
import { CERTIFICATE_CSR, SERVICE_CERTIFICATE, SERVICE_CERTIFICATE_ISSUED, SERVICE_MANAGED } from './support/fixtures.mjs'
import { resetStub, scriptStub, signIn, stubRequests, waitForHydration } from './support/helpers'
import { HttpMethod } from '../types/httpmethod'

/** The certificate of the service that waits for its order, as the backend path reads. */
const ORDER_PATH = `/api/me/services/${SERVICE_CERTIFICATE.id}/certificate`

test.beforeEach(async ({ context, request, baseURL }) => {
  await resetStub(request)
  await signIn(context, baseURL ?? 'http://127.0.0.1:3100')
})

/**
 * Opens a service and waits for its certificate panel.
 *
 * @param page - The page.
 * @param id - The service id.
 * @returns Resolves once the panel is shown.
 */
const openCertificate = async (page: import('@playwright/test').Page, id: number): Promise<void> => {
  await page.goto(`/client/services/${id}`)
  await waitForHydration(page)
  await expect(page.getByTestId('service-certificate')).toBeVisible()
}

/**
 * Fills the organization fieldset of the order form.
 *
 * @param page - The page.
 * @returns Resolves once the fields are filled.
 */
const fillOrganization = async (page: import('@playwright/test').Page): Promise<void> => {
  await page.getByTestId('service-certificate-org-name').fill('Example GmbH')
  await page.getByTestId('service-certificate-org-address').fill('Main Street 1')
  await page.getByTestId('service-certificate-org-city').fill('Berlin')
  await page.getByTestId('service-certificate-org-country').fill('de')
  await page.getByTestId('service-certificate-org-phone').fill('+4930123456')
  await page.getByTestId('service-certificate-org-given-name').fill('Ada')
  await page.getByTestId('service-certificate-org-family-name').fill('Example')
  await page.getByTestId('service-certificate-org-contact-email').fill('ada@example.com')
  await page.getByTestId('service-certificate-org-contact-phone').fill('+4930123457')
}

test('a service that is not a certificate shows no certificate panel', async ({ page }) => {
  await page.goto(`/client/services/${SERVICE_MANAGED.id}`)
  await waitForHydration(page)
  await expect(page.getByTestId('service-details')).toBeVisible()

  await expect(page.getByTestId('service-certificate')).toHaveCount(0)
})

test('an order is sent with the CSR and the organization, then the validation steps show', async ({ page, request }) => {
  await openCertificate(page, SERVICE_CERTIFICATE.id)
  await expect(page.getByTestId('service-certificate-status')).toBeVisible()
  await expect(page.getByTestId('service-certificate-organization')).toBeVisible()

  await page.getByTestId('service-certificate-csr').fill(CERTIFICATE_CSR)
  await page.getByTestId('service-certificate-sans').fill('www.example.com')
  await page.getByTestId('service-certificate-approver').fill('admin@example.com')
  await fillOrganization(page)
  await page.getByTestId('service-certificate-submit').click()

  await expect(page.getByTestId('service-certificate-submitted')).toBeVisible()
  await expect(page.getByTestId('service-certificate-progress')).toBeVisible()
  await expect(page.getByTestId('service-certificate-step')).toHaveCount(2)
  await expect(page.getByTestId('service-certificate-order')).toHaveCount(0)

  const sent = (await stubRequests(request)).find(r => r.method === HttpMethod.Post && r.path === ORDER_PATH)
  expect(sent?.body).toMatchObject({
    csrPem: CERTIFICATE_CSR,
    sans: ['www.example.com'],
    dcvMethod: 'Email',
    approverEmail: 'admin@example.com',
    organization: { organizationName: 'Example GmbH', countryCode: 'DE', region: null },
  })
})

test('a private key is refused in the browser and never sent', async ({ page, request }) => {
  await openCertificate(page, SERVICE_CERTIFICATE.id)

  await page.getByTestId('service-certificate-csr').fill('-----BEGIN PRIVATE KEY-----\nNOT-A-REAL-KEY\n-----END PRIVATE KEY-----')
  await page.getByTestId('service-certificate-approver').fill('admin@example.com')
  await fillOrganization(page)
  await page.getByTestId('service-certificate-submit').click()

  await expect(page.getByTestId('ui-form-error')).toBeVisible()
  expect((await stubRequests(request)).some(r => r.method === HttpMethod.Post && r.path === ORDER_PATH)).toBe(false)
})

test('the file proof is not offered once a name is a wildcard', async ({ page }) => {
  await openCertificate(page, SERVICE_CERTIFICATE.id)

  await page.getByTestId('service-certificate-dcv').click()
  await expect(page.getByTestId('ui-select-option-Http')).toBeVisible()
  await page.keyboard.press('Escape')

  await page.getByTestId('service-certificate-sans').fill('*.example.com')
  await page.getByTestId('service-certificate-dcv').click()
  await expect(page.getByTestId('ui-select-option-Email')).toBeVisible()
  await expect(page.getByTestId('ui-select-option-Http')).toHaveCount(0)
})

test('the API refusal is shown as the API wrote it', async ({ page, request }) => {
  await scriptStub(request, { method: HttpMethod.Post, path: ORDER_PATH, status: 400, code: 'CERTIFICATE_CSR_KEY_WEAK', detail: 'The key of the request is too short.' })
  await openCertificate(page, SERVICE_CERTIFICATE.id)

  await page.getByTestId('service-certificate-csr').fill(CERTIFICATE_CSR)
  await page.getByTestId('service-certificate-approver').fill('admin@example.com')
  await fillOrganization(page)
  await page.getByTestId('service-certificate-submit').click()

  await expect(page.getByTestId('ui-form-error')).toContainText('too short')
})

test('an issued certificate shows its validity and serial and saves its three files', async ({ page }) => {
  await openCertificate(page, SERVICE_CERTIFICATE_ISSUED.id)

  await expect(page.getByTestId('service-certificate-serial')).toContainText('AB:CD:01')
  await expect(page.getByTestId('service-certificate-not-after')).toBeVisible()
  await expect(page.getByTestId('service-certificate-organization')).toHaveCount(0)

  for (const [file, name] of [['leaf', 'certificate.crt'], ['chain', 'ca-bundle.crt'], ['full', 'fullchain.pem']] as const) {
    const download = page.waitForEvent('download')
    await page.getByTestId(`service-certificate-download-${file}`).click()
    expect((await download).suggestedFilename()).toBe(name)
  }
})

test('an issued certificate is reissued with a new CSR', async ({ page, request }) => {
  await openCertificate(page, SERVICE_CERTIFICATE_ISSUED.id)

  await page.getByTestId('service-certificate-csr').fill(CERTIFICATE_CSR)
  await page.getByTestId('service-certificate-approver').fill('admin@example.com')
  await page.getByTestId('service-certificate-submit').click()

  await expect(page.getByTestId('service-certificate-submitted')).toBeVisible()
  await expect(page.getByTestId('service-certificate-progress')).toBeVisible()
  const sent = (await stubRequests(request)).find(r => r.method === HttpMethod.Post && r.path === `${ORDER_PATH.replace(String(SERVICE_CERTIFICATE.id), String(SERVICE_CERTIFICATE_ISSUED.id))}/reissue`)
  expect(sent?.body).toMatchObject({ csrPem: CERTIFICATE_CSR, dcvMethod: 'Email' })
  expect(sent?.body).not.toHaveProperty('organization')
})

test('the panel fits a phone screen without sideways scrolling', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await openCertificate(page, SERVICE_CERTIFICATE.id)

  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
  expect(overflow).toBeLessThanOrEqual(1)
})
