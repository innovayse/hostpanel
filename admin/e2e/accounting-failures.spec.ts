/**
 * Failed accounting deliveries flow: the screen lists the failed events with a link to the invoice and the deleted
 * document marked, retrying asks first, posts and reloads the list, and the empty state shows when nothing failed.
 */
import { HttpMethod } from '../src/types/http'
import { expect, test } from '@playwright/test'
import { failedEvents, failedEventsPage } from './fixtures/accountingFailures'
import { toastWith } from './support/locators'
import { json, stubApi } from './support/stubApi'

test('the screen lists the failed deliveries', async ({ page }) => {
  await stubApi(page, {
    signedIn: true,
    routes: [json(HttpMethod.Get, '/api/billing/accounting-events/failed', failedEventsPage(failedEvents))],
  })

  await page.goto('/billing/accounting-failures')

  await expect(page.getByTestId('billing-accounting-failures-table')).toContainText('ledger-sync')
  await expect(page.getByTestId('billing-accounting-failures-table')).toContainText('Invoice paid')
  await expect(page.getByTestId('billing-accounting-failures-invoice-11')).toHaveAttribute('href', '/billing/5')
  await expect(page.getByTestId('billing-accounting-failures-table')).toContainText('#7 (deleted)')
})

test('retrying asks first, posts, and the list reloads', async ({ page }) => {
  let stored = [...failedEvents]
  const api = await stubApi(page, {
    signedIn: true,
    routes: [
      { method: HttpMethod.Get, path: '/api/billing/accounting-events/failed', respond: () => ({ body: failedEventsPage(stored) }) },
      {
        method: HttpMethod.Post,
        path: '/api/billing/accounting-events/11/retry',
        respond: () => {
          stored = stored.filter(event => event.id !== 11)
          return { status: 204 }
        },
      },
    ],
  })

  await page.goto('/billing/accounting-failures')
  await page.getByTestId('billing-accounting-failures-retry-11').click()
  // Nothing is sent until the dialog is confirmed.
  expect(api.callsTo(HttpMethod.Post, '/api/billing/accounting-events/11/retry')).toHaveLength(0)
  await page.getByTestId('dialog-confirm').click()

  await expect(toastWith(page, 'Retry requested.')).toBeVisible()
  await expect(page.getByTestId('billing-accounting-failures-retry-11')).toHaveCount(0)
  await expect(page.getByTestId('billing-accounting-failures-retry-12')).toBeVisible()
  expect(api.callsTo(HttpMethod.Post, '/api/billing/accounting-events/11/retry')).toHaveLength(1)
})

test('the empty state shows when nothing failed', async ({ page }) => {
  await stubApi(page, {
    signedIn: true,
    routes: [json(HttpMethod.Get, '/api/billing/accounting-events/failed', failedEventsPage([]))],
  })

  await page.goto('/billing/accounting-failures')

  await expect(page.getByTestId('billing-accounting-failures-table')).toContainText('No failed accounting deliveries.')
})
