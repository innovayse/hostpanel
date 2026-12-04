/**
 * Flow: a signed-in client opens a catalogue page directly.
 *
 * The server render does not know the client's currency and the browser does before the page's
 * setup runs, so a catalogue read keyed without the currency hydrated from the server's payload and
 * the page lost its products once the app was interactive (#662 for the other price reads).
 */
import { expect, test } from './support/test'
import { HOSTING_GROUP, PLAN_PRO } from './support/fixtures.mjs'
import { PortalSettingKey } from '../constants/portalSettingKey'
import { resetStub, setPortalSetting, signIn, waitForHydration } from './support/helpers'

test.beforeEach(async ({ context, request, baseURL }) => {
  await resetStub(request)
  await signIn(context, baseURL ?? 'http://127.0.0.1:3100')
})

test('the product page keeps its plans, their prices and the trial', async ({ page }) => {
  await page.goto('/products/web-hosting')
  await waitForHydration(page)

  await expect(page.getByTestId(`product-plan-${PLAN_PRO.id}`).getByTestId('product-plan-price')).toContainText('15.00')
  await expect(page.getByTestId(`product-trial-${PLAN_PRO.id}`)).toBeVisible()
  await expect(page.getByTestId('product-not-found')).toHaveCount(0)
})

test('the configure page keeps its product', async ({ page }) => {
  await page.goto(`/configure/${PLAN_PRO.id}?trial=1`)
  await waitForHydration(page)

  await expect(page.getByTestId('configure-trial-length')).toContainText('14')
  await expect(page.getByTestId('configure-start-trial')).toBeEnabled()
})

test('the products list keeps its families', async ({ page }) => {
  await page.goto('/products')
  await waitForHydration(page)

  await expect(page.getByTestId('products-page')).toContainText(HOSTING_GROUP.name)
})

test('the classic home page keeps its product families', async ({ page, request }) => {
  await setPortalSetting(request, PortalSettingKey.Template, 'classic')
  await page.goto('/')
  await waitForHydration(page)

  await expect(page.getByTestId('home-products-grid')).toContainText(HOSTING_GROUP.name)
})

test.afterEach(async ({ request }) => {
  await resetStub(request)
})
