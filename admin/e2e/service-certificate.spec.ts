/**
 * TLS certificate services in the admin: the service detail page shows the certificate panel (status, product, names, domain checks
 * with their instructions) in place of the hosting account commands, offers only the commands the status allows, and revokes only
 * after the main name is typed in a dialog that says the revocation cannot be undone. Every flow runs at a phone, a tablet and a
 * desktop width and never scrolls the page sideways.
 */
import { HttpMethod } from '../src/types/http'
import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import { adaDetail } from './fixtures/clients'
import { activeServiceDetail } from './fixtures/services'
import { ProductStatus, ProductType } from '../src/types/productenums'
import type { Product } from '../src/types/product'
import { fieldOf, toastWith } from './support/locators'
import { json, stubApi } from './support/stubApi'
import type { StubApi } from './support/stubApi'

/** The widths every flow runs at: a phone, a tablet and a desktop. */
const VIEWPORTS = [
  { name: 'phone 375x812', width: 375, height: 812 },
  { name: 'tablet 768x1024', width: 768, height: 1024 },
  { name: 'desktop 1440x900', width: 1440, height: 900 },
] as const

/** Address of the service detail page. */
const pageUrl = `/clients/${activeServiceDetail.clientId}/services/${activeServiceDetail.id}`

/** Path of the service's certificate endpoint. */
const certificatePath = `/api/admin/services/${activeServiceDetail.id}/certificate`

/** The certificate product the service was ordered with. */
const certificateProduct: Product = {
  id: activeServiceDetail.productId,
  isOneTime: false,
  groupId: 1,
  name: 'Domain certificate',
  description: null,
  website: null,
  slug: null,
  packageName: 'dv-1',
  type: ProductType.Ssl,
  status: ProductStatus.Active,
  pricing: { monthly: null, quarterly: null, semiAnnual: null, annual: null, biennial: null },
  prices: [],
  serverGroupId: null,
  isFeatured: false,
  sortOrder: 1,
  sku: null,
  metadata: null,
  gracePeriodDays: 0,
  isDigitalService: false,
  maxActiveServices: null,
  onePerClient: false,
  panelOptions: null,
  clientMayReinstall: false,
  provisionAsReseller: false,
  allowClientForcePowerOff: false,
  trial: { enabled: false, days: 14, autoConvert: true, reminderDays: [3, 1], gracePeriodDays: 3 },
  imageId: null,
  rebuildImageIds: [],
  locationIds: [],
  licenceProductId: null,
  certificateServerId: null,
}

/**
 * A certificate as the API reports it.
 *
 * @param overrides - Fields to change on the issued default.
 * @returns The certificate.
 */
const certificateOf = (overrides: Record<string, unknown> = {}): Record<string, unknown> => ({
  serviceId: activeServiceDetail.id,
  status: 'Issued',
  productCode: 'dv-1',
  product: { id: 'dv-1', name: 'Domain certificate', validationLevel: 'Domain', coverage: 'Single', maxSans: 1, termsMonths: [12], cost: 9.5, currency: 'USD' },
  termMonths: 12,
  commonName: 'engines.example.test',
  sans: [],
  dcvMethod: 'Http',
  approverEmail: null,
  organizationName: null,
  validationSteps: [],
  hasCertificate: true,
  serialNumber: 'AB12CD',
  notBefore: '2026-10-01T00:00:00Z',
  notAfter: '2027-10-01T00:00:00Z',
  failureCode: null,
  submittedAt: '2026-10-01T00:00:00Z',
  checkedAt: '2026-10-02T00:00:00Z',
  provisioningRef: 'ord-1',
  previousProvisioningRef: null,
  canRevoke: true,
  ...overrides,
})

/**
 * Stubs the backend the detail page reads, with the given certificate and the commands the test lets the page call.
 *
 * @param page - The page under test.
 * @param certificate - What the certificate endpoint answers.
 * @param commands - The command endpoints and what they answer.
 * @returns The recorder handle.
 */
const stubCertificatePage = (page: Page, certificate: Record<string, unknown>, commands: Record<string, Record<string, unknown>> = {}): Promise<StubApi> =>
  stubApi(page, {
    signedIn: true,
    routes: [
      ...Object.entries(commands).map(([command, answer]) => json(HttpMethod.Post, `${certificatePath}/${command}`, answer)),
      json(HttpMethod.Get, certificatePath, certificate),
      json(HttpMethod.Get, `/api/services/${activeServiceDetail.id}`, activeServiceDetail),
      json(HttpMethod.Get, `/api/clients/${adaDetail.id}`, adaDetail),
      json(HttpMethod.Get, '/api/services', { items: [], pageNumber: 1, pageSize: 100, totalCount: 0, totalPages: 0 }),
      json(HttpMethod.Get, '/api/admin/servers/options', []),
      json(HttpMethod.Get, '/api/products', [certificateProduct]),
    ],
  })

/**
 * Asserts the page does not scroll sideways.
 *
 * @param page - The page under test.
 */
const expectNoSidewaysScroll = async (page: Page): Promise<void> => {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)
  expect(overflow).toBeLessThanOrEqual(0)
}

for (const viewport of VIEWPORTS) {
  test.describe(viewport.name, () => {
    test.use({ viewport: { width: viewport.width, height: viewport.height } })

    test('shows the certificate with its domain checks and instructions, and no hosting account commands', async ({ page }) => {
      await stubCertificatePage(page, certificateOf({
        status: 'Validating',
        hasCertificate: false,
        serialNumber: null,
        notBefore: null,
        notAfter: null,
        validationSteps: [
          { name: 'engines.example.test', method: 'Http', status: 'Pending', approverEmail: null, httpUrl: 'http://engines.example.test/.well-known/check.txt', httpContent: 'token-1', cnameHost: null, cnameTarget: null, txtRecordName: null, txtRecordValue: null },
        ],
      }))

      await page.goto(pageUrl)

      await expect(page.getByTestId('service-certificate-status')).toHaveText('Validating')
      await expect(page.getByTestId('service-certificate-product')).toContainText('Domain certificate')
      await expect(page.getByTestId('service-certificate-step-instruction').first()).toContainText('http://engines.example.test/.well-known/check.txt')
      await expect(page.getByTestId('service-certificate-refresh')).toBeVisible()
      await expect(page.getByTestId('service-certificate-cancel')).toBeVisible()
      await expect(page.getByTestId('service-certificate-revoke')).toHaveCount(0)
      await expect(page.getByTestId('client-service-change-package')).toHaveCount(0)
      await expectNoSidewaysScroll(page)
    })

    test('revokes an issued certificate only after the main name is typed', async ({ page }) => {
      const api = await stubCertificatePage(page, certificateOf(), { revoke: certificateOf({ status: 'Revoked' }) })

      await page.goto(pageUrl)
      await page.getByTestId('service-certificate-revoke').click()

      await expect(page.getByTestId('service-certificate-revoke-warning')).toBeVisible()
      const confirm = page.getByTestId('service-certificate-revoke-confirm')
      await expect(confirm).toBeDisabled()
      await fieldOf(page, 'service-certificate-revoke-input').fill('wrong.example')
      await expect(confirm).toBeDisabled()
      expect(api.callsTo(HttpMethod.Post, `${certificatePath}/revoke`)).toHaveLength(0)

      await fieldOf(page, 'service-certificate-revoke-input').fill('engines.example.test')
      await expect(confirm).toBeEnabled()
      await confirm.click()

      await expect(toastWith(page, 'The certificate was revoked.')).toBeVisible()
      const revokes = api.callsTo(HttpMethod.Post, `${certificatePath}/revoke`)
      expect(revokes).toHaveLength(1)
      expect(revokes[0]?.body).toEqual({ confirm: true })
      await expect(page.getByTestId('service-certificate-status')).toHaveText('Revoked')
      await expect(page.getByTestId('service-certificate-revoke')).toHaveCount(0)
      await expectNoSidewaysScroll(page)
    })
  })
}
