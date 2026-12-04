/**
 * Flow: a free trial.
 *
 * A guest asks for a plan's trial (no billing cycle, nothing due), signs in, comes back and starts it;
 * a running trial is upgraded to paid early, which happens only after the confirmation.
 */
import { expect, test } from './support/test'
import { CLIENT_CREDENTIALS, PLAN_PRO, SERVICE_TRIAL } from './support/fixtures.mjs'
import { resetStub, signIn, stubRequests, waitForHydration } from './support/helpers'

/** The route a trial is started on. */
const startPath = '/api/me/services/trial'

test.beforeEach(async ({ request }) => {
  await resetStub(request)
})

test('a guest signs in and comes back to start the trial, with no billing cycle and nothing to pay', async ({ page, request }) => {
  await page.goto(`/configure/${PLAN_PRO.id}?trial=1`)
  await waitForHydration(page)
  await expect(page.getByTestId('configure-trial-length')).toContainText('14')
  await expect(page.getByTestId('configure-total')).toHaveCount(0)
  await page.getByTestId('configure-start-trial').click()

  await page.getByTestId('login-email').fill(CLIENT_CREDENTIALS.email)
  await page.getByTestId('login-password').fill(CLIENT_CREDENTIALS.password)
  await page.getByTestId('login-submit').click()
  await expect(page).toHaveURL(new RegExp(`/configure/${PLAN_PRO.id}\\?trial=1$`))
  expect((await stubRequests(request)).some(r => r.path === startPath)).toBe(false)
  await page.getByTestId('configure-start-trial').click()

  await expect(page).toHaveURL(/\/client\/services/)
  const sent = (await stubRequests(request)).filter(r => r.method === 'POST' && r.path === startPath)
  expect(sent).toHaveLength(1)
  expect(sent[0]?.body).toMatchObject({ productId: PLAN_PRO.id })
})

test('a running trial is upgraded to paid only after the confirmation', async ({ page, context, request, baseURL }) => {
  await signIn(context, baseURL ?? 'http://127.0.0.1:3100')
  const upgradePath = `/api/me/services/${SERVICE_TRIAL.id}/upgrade-trial`
  await page.goto(`/client/services/${SERVICE_TRIAL.id}`)
  await waitForHydration(page)
  await expect(page.getByTestId('service-trial-badge').first()).toBeVisible()

  await page.getByTestId(`service-trial-upgrade-open-${SERVICE_TRIAL.id}`).click()
  expect((await stubRequests(request)).some(r => r.path === upgradePath)).toBe(false)
  await page.getByTestId('ui-confirm-confirm').click()

  await expect(page.getByTestId('service-trial-upgraded')).toBeVisible()
  await expect(page.getByTestId('service-trial-upgrade')).toHaveCount(0)
  expect((await stubRequests(request)).filter(r => r.method === 'POST' && r.path === upgradePath)).toHaveLength(1)
})
