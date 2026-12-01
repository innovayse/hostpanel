/**
 * Flow: the server controls of a virtual server on its service page.
 *
 * A service that is a virtual server shows a card of controls and its usage; a service that is not shows none. Stop and restart
 * ask for a confirmation before anything is sent, a rebuild names the chosen image and shows the new root password once, a new root
 * password is shown once and cleared when dismissed, the console is opened in a new window and its address is never drawn, and the
 * API's refusal is shown as it was written. Every flow is checked at a phone, a tablet and a desktop size, where the card must
 * never scroll the page sideways.
 *
 * The service used has no domain, for the reason given at `SERVICE_MANAGED` in the fixtures.
 */
import type { Page } from '@playwright/test'
import { expect, test } from './support/test'
import {
  SERVICE_MANAGED,
  SERVICE_VIRTUAL_SERVER,
  VIRTUAL_SERVER_CONSOLE_URL,
  VIRTUAL_SERVER_REBUILD_IMAGE,
  VIRTUAL_SERVER_PASSWORD
} from './support/fixtures.mjs'
import { resetStub, scriptStub, signIn, stubRequests, waitForHydration } from './support/helpers'
import { HttpMethod } from '../types/httpmethod'

/** The sizes the card is checked at: phone, tablet and desktop. */
const SIZES = [
  { name: 'phone', width: 375, height: 812 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'desktop', width: 1440, height: 900 }
] as const

/** The backend path of one action of the virtual server's routes. */
const serverPath = (action: string): string => `/api/me/services/${SERVICE_VIRTUAL_SERVER.id}/server/${action}`

test.beforeEach(async ({ context, request, baseURL }) => {
  await resetStub(request)
  await signIn(context, baseURL ?? 'http://127.0.0.1:3100')
})

/**
 * Opens the virtual server's service page and waits until its controls and its usage are on screen.
 *
 * @param page - The page.
 * @returns Resolves once the usage meters are drawn.
 */
const openServer = async (page: Page): Promise<void> => {
  await page.goto(`/client/services/${SERVICE_VIRTUAL_SERVER.id}`)
  await waitForHydration(page)
  await expect(page.getByTestId('service-server-actions')).toBeVisible()
  await expect(page.getByTestId('server-meter')).toHaveCount(4)
}

for (const size of SIZES) {
  test.describe(`${size.name} (${size.width}x${size.height})`, () => {
    test.beforeEach(async ({ page }) => {
      await page.setViewportSize({ width: size.width, height: size.height })
    })

    test('the card offers the controls and the usage the API allows, and fits the screen', async ({ page }) => {
      await openServer(page)

      await expect(page.getByTestId('server-state')).toContainText('Running')
      for (const control of ['start', 'stop', 'reboot', 'root-password', 'console', 'rebuild']) {
        await expect(page.getByTestId(`server-action-${control}`)).toBeVisible()
      }
      await expect(page.getByTestId('server-usage-read-at')).toBeVisible()
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
      expect(overflow).toBeLessThanOrEqual(1)
    })

    test('stop asks first, sends nothing until confirmed, then the state follows', async ({ page, request }) => {
      await openServer(page)

      await page.getByTestId('server-action-stop').click()
      await expect(page.getByTestId('ui-confirm-dialog')).toBeVisible()
      expect((await stubRequests(request)).some((r) => r.method === HttpMethod.Post && r.path === serverPath('stop'))).toBe(false)

      await page.getByTestId('ui-confirm-confirm').click()

      await expect(page.getByTestId('server-state')).toContainText('Stopped')
      expect((await stubRequests(request)).filter((r) => r.method === HttpMethod.Post && r.path === serverPath('stop'))).toHaveLength(1)
    })

    test('a rebuild names the image, sends only its id and shows the new root password once', async ({ page, request }) => {
      await openServer(page)
      const image = VIRTUAL_SERVER_REBUILD_IMAGE

      await page.getByTestId('server-rebuild-image').click()
      await page.getByTestId(`ui-select-option-${image.id}`).click()
      await page.getByTestId('server-action-rebuild').click()
      await expect(page.getByTestId('ui-confirm-dialog')).toContainText(image.name)
      await page.getByTestId('ui-confirm-confirm').click()

      await expect(page.getByTestId('server-root-password')).toHaveText(VIRTUAL_SERVER_PASSWORD)
      const sent = (await stubRequests(request)).find((r) => r.method === HttpMethod.Post && r.path === serverPath('rebuild'))
      expect(sent?.body).toEqual({ imageId: image.id })

      await page.getByTestId('server-root-password-dismiss').click()
      await expect(page.getByTestId('server-root-password-box')).toHaveCount(0)
      await expect(page.locator('body')).not.toContainText(VIRTUAL_SERVER_PASSWORD)
    })

    test('a new root password is asked for after a confirmation, shown once and cleared when dismissed', async ({ page }) => {
      await openServer(page)

      await page.getByTestId('server-action-root-password').click()
      await page.getByTestId('ui-confirm-confirm').click()

      await expect(page.getByTestId('server-root-password')).toHaveText(VIRTUAL_SERVER_PASSWORD)
      await page.getByTestId('server-root-password-dismiss').click()
      await expect(page.getByTestId('server-root-password')).toHaveCount(0)
    })

    test('the console opens in a new window and its address is never drawn on the page', async ({ page }) => {
      await page.addInitScript(() => {
        const opened: string[] = []
        ;(window as unknown as { __opened: string[] }).__opened = opened
        window.open = (url?: string | URL) => {
          opened.push(String(url))
          return null
        }
      })
      await openServer(page)

      await page.getByTestId('server-action-console').click()

      await expect.poll(() => page.evaluate(() => (window as unknown as { __opened: string[] }).__opened)).toEqual([VIRTUAL_SERVER_CONSOLE_URL])
      await expect(page.locator('body')).not.toContainText(VIRTUAL_SERVER_CONSOLE_URL)
    })

    test('the API refusal is shown in the card as it was written and the page keeps working', async ({ page, request }) => {
      await scriptStub(request, {
        method: HttpMethod.Post,
        path: serverPath('start'),
        status: 502,
        code: 'SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED',
        detail: 'The virtual server platform did not complete the action.'
      })
      await openServer(page)

      await page.getByTestId('server-action-start').click()

      await expect(page.getByTestId('server-actions-error')).toContainText('did not complete the action')
      await expect(page.getByTestId('server-usage')).toBeVisible()
    })
  })
}

test('a service that is not a virtual server shows no server controls', async ({ page }) => {
  await page.goto(`/client/services/${SERVICE_MANAGED.id}`)
  await waitForHydration(page)

  await expect(page.getByTestId('service-details')).toBeVisible()
  await expect(page.getByTestId('service-server-actions')).toHaveCount(0)
})
