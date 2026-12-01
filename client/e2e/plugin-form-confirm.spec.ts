/**
 * Flow: a plugin form that asks before it sends (#1453).
 *
 * The fake plugin's settings page holds a form whose submit names a `confirm` question. On a phone, a tablet and a
 * desktop screen the reader fills the form and submits it: a confirmation dialog opens and no plugin call is made.
 * Cancelling closes it and still sends nothing. Confirming sends exactly one call, carrying the values as they were when
 * the form was submitted, even when the field changed while the dialog was open. The dialog, whose question is long,
 * fits the screen: nothing of it lies outside the viewport and the page does not scroll sideways.
 */
import type { APIRequestContext, Page } from '@playwright/test'
import { expect, test } from './support/test'
import { PLUGIN_ID, PLUGIN_TEXTS } from './support/fixtures.mjs'
import { resetStub, signIn, stubRequests, waitForHydration } from './support/helpers'

/** The screens the flow is checked on. */
const VIEWPORTS = [
  { name: 'phone', width: 375, height: 812 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'desktop', width: 1440, height: 900 },
] as const

/** The path the form's values are sent to. */
const SUBMIT_PATH = `/api/client/plugins/${PLUGIN_ID}/settings`

/** The texts the page and the dialog show. */
const text = PLUGIN_TEXTS.en

test.beforeEach(async ({ context, request, baseURL }) => {
  await resetStub(request)
  await signIn(context, baseURL ?? 'http://127.0.0.1:3100')
})

/**
 * Counts the calls the form has sent to the plugin so far.
 *
 * @param request Playwright's API request context.
 * @returns The bodies of the calls, oldest first.
 */
const submitted = async (request: APIRequestContext): Promise<Array<Record<string, unknown> | null>> => (await stubRequests(request))
  .filter(r => r.method === 'POST' && r.path === SUBMIT_PATH)
  .map(r => r.body)

/**
 * Opens the settings page at the given size and submits the form with a title typed in.
 *
 * @param page The page to drive.
 * @param size The screen to open it on.
 * @param size.width The viewport width.
 * @param size.height The viewport height.
 * @returns Resolves once the confirmation dialog is open.
 */
const openConfirmation = async (page: Page, size: { width: number, height: number }): Promise<void> => {
  await page.setViewportSize(size)
  await page.goto(`/client/apps/${PLUGIN_ID}/settings`)
  await waitForHydration(page)
  await page.getByTestId('plugin-form-title').fill('First title')
  await page.getByTestId('plugin-form-submit').click()
  await expect(page.getByTestId('ui-confirm-dialog')).toBeVisible()
}

for (const { name, width, height } of VIEWPORTS) {
  test.describe(`${name} (${width}x${height})`, () => {
    test('the dialog asks the question and fits the screen', async ({ page, request }) => {
      await openConfirmation(page, { width, height })

      await expect(page.getByTestId('ui-confirm-dialog')).toContainText(text.confirm)
      expect(await submitted(request)).toHaveLength(0)

      // Nothing the reader needs lies outside the viewport, and the page itself does not scroll sideways.
      for (const id of ['ui-confirm-dialog', 'ui-confirm-cancel', 'ui-confirm-confirm']) {
        const box = await page.getByTestId(id).boundingBox()
        expect(box, id).not.toBeNull()
        expect(box!.x, id).toBeGreaterThanOrEqual(0)
        expect(box!.x + box!.width, id).toBeLessThanOrEqual(width)
      }
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
      expect(overflow).toBeLessThanOrEqual(0)
    })

    test('cancelling sends nothing', async ({ page, request }) => {
      await openConfirmation(page, { width, height })

      await page.getByTestId('ui-confirm-cancel').click()

      await expect(page.getByTestId('ui-confirm-dialog')).toBeHidden()
      await page.waitForTimeout(500)
      expect(await submitted(request)).toHaveLength(0)
    })

    test('confirming sends one call with the values of the submit', async ({ page, request }) => {
      await openConfirmation(page, { width, height })

      // The field changes while the question is open: what is sent is still what was submitted.
      await page.getByTestId('plugin-form-title').fill('Changed title')
      await page.getByTestId('ui-confirm-confirm').click()

      await expect(page.getByTestId('ui-confirm-dialog')).toBeHidden()
      await expect.poll(async () => (await submitted(request)).length).toBe(1)
      expect(await submitted(request)).toEqual([{ title: 'First title' }])
    })
  })
}
