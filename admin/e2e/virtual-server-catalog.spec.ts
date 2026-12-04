/**
 * Virtual server platforms in the admin: the product form chooses the plan and the image (and the images a client may rebuild from)
 * from the lists the platform returns instead of a typed package name, ticks the locations a server may be created in (a location that
 * does not offer the chosen plan cannot be ticked), keeps the typed name for a server group whose plugin is no
 * virtual server platform, and the servers screen compares a platform's servers with the host's services in a read-only dialog,
 * with a neutral state when the platform cannot list. Every flow runs at a phone, a tablet and a desktop width and never scrolls the
 * page sideways.
 */
import { HttpMethod } from '../src/types/http'
import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import { usd } from './fixtures/currencies'
import {
  panelPluginGroup,
  panelPluginServer,
  platformGroup,
  platformImages,
  platformLocations,
  platformPlans,
  platformReconciliation,
  platformServer,
  serverPage,
  virtualServerModules,
  virtualServerRefusal,
} from './fixtures/servers'
import { fieldOf } from './support/locators'
import { json, stubApi } from './support/stubApi'
import type { StubApi } from './support/stubApi'

/** The widths every flow runs at: a phone, a tablet and a desktop. */
const VIEWPORTS = [
  { name: 'phone 375x812', width: 375, height: 812 },
  { name: 'tablet 768x1024', width: 768, height: 1024 },
  { name: 'desktop 1440x900', width: 1440, height: 900 },
] as const

/** An empty product group list entry the create dialog can pick. */
const group = { id: 5, name: 'Cloud products', description: null, isActive: true, productCount: 0, allowedPaymentMethods: [] }

/** The paged answer of a list with no row. */
const noProducts = { items: [], totalCount: 0, pageNumber: 1, pageSize: 20, totalPages: 0 }

/** The address of the platform server's virtual server reads. */
const platformPath = (read: string): string => `/api/admin/servers/${platformServer.id}/virtual-server/${read}`

/**
 * Stubs what the product form loads, with the platform's plans and images.
 *
 * @param page - The page under test.
 * @returns The stubbed API, to read the requests it saw.
 */
const stubProductForm = (page: Page): Promise<StubApi> =>
  stubApi(page, {
    signedIn: true,
    routes: [
      json(HttpMethod.Get, '/api/admin/products', noProducts),
      json(HttpMethod.Get, '/api/products/groups', [group]),
      json(HttpMethod.Get, '/api/admin/currencies', [usd]),
      json(HttpMethod.Get, '/api/admin/server-groups', [platformGroup, panelPluginGroup]),
      json(HttpMethod.Get, '/api/admin/servers/modules', virtualServerModules),
      json(HttpMethod.Get, '/api/product-features', []),
      json(HttpMethod.Get, platformPath('plans'), platformPlans),
      json(HttpMethod.Get, platformPath('images'), platformImages),
      json(HttpMethod.Get, platformPath('locations'), platformLocations),
      json(HttpMethod.Get, `/api/admin/servers/${panelPluginServer.id}/virtual-server/plans`, virtualServerRefusal('SERVER_NOT_VIRTUAL_SERVER'), 409),
      json(HttpMethod.Post, '/api/products', 12, 201),
    ],
  })

/**
 * Opens the create dialog and picks a server group.
 *
 * @param page - The page under test.
 * @param groupName - The name of the server group to pick.
 */
const openFormWithServerGroup = async (page: Page, groupName: string): Promise<void> => {
  await page.goto('/settings/products')
  await page.getByTestId('products-create').click()
  await fieldOf(page, 'product-form-name').fill('Cloud plan')
  await page.getByTestId('product-form-server-group').getByTestId('ui-select-trigger').click()
  await page.getByTestId('ui-select-option').filter({ hasText: new RegExp(`^${groupName}$`) }).click()
}

/**
 * Asserts the page does not scroll sideways.
 *
 * @param page - The page under test.
 */
const expectNoSidewaysScroll = async (page: Page): Promise<void> => {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)
  expect(overflow).toBeLessThanOrEqual(1)
}

for (const viewport of VIEWPORTS) {
  test.describe(viewport.name, () => {
    test.use({ viewport: { width: viewport.width, height: viewport.height } })

    test('the product form chooses the plan, the image and the rebuild images from the platform', async ({ page }) => {
      const api = await stubProductForm(page)

      await openFormWithServerGroup(page, 'Cloud')

      await expect(page.getByTestId('product-form-plan')).toBeVisible()
      await expect(page.getByTestId('product-form-package')).toHaveCount(0)
      await page.getByTestId('product-form-plan').getByTestId('ui-select-trigger').click()
      await expect(page.getByTestId('ui-select-option').filter({ hasText: 'Small · 2 vCPU · 4 GB RAM · 80 GB disk' })).toBeVisible()
      await page.getByTestId('ui-select-option').filter({ hasText: /^Large$/ }).click()
      await page.getByTestId('product-form-image').getByTestId('ui-select-trigger').click()
      await page.getByTestId('ui-select-option').filter({ hasText: /^Debian 12$/ }).click()
      await page.getByTestId('product-form-rebuild-image-img-ubuntu').click()
      await page.getByTestId('product-form-rebuild-image-img-debian').click()
      await expectNoSidewaysScroll(page)
      await page.getByTestId('product-form').evaluate((form) => (form as HTMLFormElement).requestSubmit())

      await expect.poll(() => api.callsTo(HttpMethod.Post, '/api/products').length).toBe(1)
      expect(api.callsTo(HttpMethod.Post, '/api/products')[0]?.body).toMatchObject({
        packageName: 'Large',
        imageId: 'img-debian',
        rebuildImageIds: ['img-ubuntu', 'img-debian'],
      })
    })

    test('the product form ticks the locations a server may be created in, keeping those without the plan closed', async ({ page }) => {
      const api = await stubProductForm(page)

      await openFormWithServerGroup(page, 'Cloud')
      await page.getByTestId('product-form-plan').getByTestId('ui-select-trigger').click()
      await page.getByTestId('ui-select-option').filter({ hasText: /^Large$/ }).click()

      await expect(page.getByTestId('product-form-locations')).toBeVisible()
      await expect(page.getByTestId('product-form-location-loc-ams')).toBeDisabled()
      await page.getByTestId('product-form-location-loc-fra').click()
      await page.getByTestId('product-form-location-loc-lon').click()
      await expectNoSidewaysScroll(page)
      await page.getByTestId('product-form').evaluate((form) => (form as HTMLFormElement).requestSubmit())

      await expect.poll(() => api.callsTo(HttpMethod.Post, '/api/products').length).toBe(1)
      expect(api.callsTo(HttpMethod.Post, '/api/products')[0]?.body).toMatchObject({
        packageName: 'Large',
        locationIds: ['loc-fra', 'loc-lon'],
      })
    })

    test('a server group whose plugin is no virtual server platform keeps the typed package name', async ({ page }) => {
      const api = await stubProductForm(page)

      await openFormWithServerGroup(page, 'Hestia')

      await expect(page.getByTestId('product-form-package')).toBeVisible()
      await expect(page.getByTestId('product-form-plan')).toHaveCount(0)
      await fieldOf(page, 'product-form-package').fill('starter')
      await page.getByTestId('product-form').evaluate((form) => (form as HTMLFormElement).requestSubmit())

      await expect.poll(() => api.callsTo(HttpMethod.Post, '/api/products').length).toBe(1)
      expect(api.callsTo(HttpMethod.Post, '/api/products')[0]?.body).toMatchObject({ packageName: 'starter', imageId: '', rebuildImageIds: [] })
    })

    test('the servers screen compares the platform servers with the services and changes nothing', async ({ page }) => {
      const api = await stubApi(page, {
        signedIn: true,
        routes: [
          json(HttpMethod.Get, '/api/admin/servers', serverPage([platformServer])),
          json(HttpMethod.Get, '/api/admin/server-groups', []),
          json(HttpMethod.Get, '/api/admin/servers/modules', virtualServerModules),
          json(HttpMethod.Get, platformPath('remote-servers'), platformReconciliation),
        ],
      })

      await page.goto('/servers')
      await page.getByTestId(`server-actions-${platformServer.id}`).click()
      await page.getByTestId(`server-remote-${platformServer.id}`).click()

      await expect(page.getByTestId('server-remote-state-vm-1')).toHaveText('Linked')
      await expect(page.getByTestId('server-remote-row-vm-1')).toContainText('Service #5')
      await expect(page.getByTestId('server-remote-state-vm-2')).toHaveText('Not linked to a service')
      await expect(page.getByTestId('server-remote-state-vm-3')).toHaveText('Missing on the platform')
      await expect(page.getByTestId('server-remote-row-vm-3')).toContainText('Service #9')
      await expectNoSidewaysScroll(page)
      expect(api.calls.filter((call) => call.method !== HttpMethod.Get && !call.path.startsWith('/api/auth'))).toEqual([])
    })

    test('a platform that cannot list its servers shows a neutral state, not an error', async ({ page }) => {
      await stubApi(page, {
        signedIn: true,
        routes: [
          json(HttpMethod.Get, '/api/admin/servers', serverPage([platformServer])),
          json(HttpMethod.Get, '/api/admin/server-groups', []),
          json(HttpMethod.Get, '/api/admin/servers/modules', virtualServerModules),
          json(HttpMethod.Get, platformPath('remote-servers'), virtualServerRefusal('PANEL_OPERATION_NOT_SUPPORTED'), 409),
        ],
      })

      await page.goto('/servers')
      await page.getByTestId(`server-actions-${platformServer.id}`).click()
      await page.getByTestId(`server-remote-${platformServer.id}`).click()

      await expect(page.getByTestId('server-remote-unsupported')).toBeVisible()
      await expect(page.getByTestId('server-remote-error')).toHaveCount(0)
      await expectNoSidewaysScroll(page)
    })

    test('a built in server has no platform servers action', async ({ page }) => {
      await stubApi(page, {
        signedIn: true,
        routes: [
          json(HttpMethod.Get, '/api/admin/servers', serverPage([{ ...platformServer, id: 23, name: 'linux-1', module: 'Linux' }])),
          json(HttpMethod.Get, '/api/admin/server-groups', []),
          json(HttpMethod.Get, '/api/admin/servers/modules', virtualServerModules),
        ],
      })

      await page.goto('/servers')
      await page.getByTestId('server-actions-23').click()

      await expect(page.getByTestId('server-ssh-23')).toBeVisible()
      await expect(page.getByTestId('server-remote-23')).toHaveCount(0)
    })
  })
}
