/**
 * Notification channels flow: a card per channel, an edit saved with the whole choice, a test message that shows its
 * outcome and reason, the client choices and delivery history, and the empty state without a channel plugin. Runs on a phone width as well, where the cards
 * stack in one column without sideways scrolling.
 */
import { HttpMethod } from '../src/types/http'
import { expect, test } from '@playwright/test'
import { NotificationClientAddressKind } from '../src/types/notificationChannel'
import type { NotificationChannelsDocument } from '../src/types/notificationChannel'
import { json, stubApi } from './support/stubApi'

/** One ready channel and one that is turned off. */
const channelsDocument: NotificationChannelsDocument = {
  kinds: ['order.created', 'invoice.paid', 'ticket.opened'],
  clientKinds: ['invoice.paid', 'ticket.staff_replied'],
  locales: ['en', 'ru', 'hy', 'de', 'es'],
  channels: [
    {
      pluginId: 'chan',
      name: 'Chan',
      available: true,
      locale: 'en',
      eventKinds: ['order.created'],
      clientAddressKind: NotificationClientAddressKind.Phone,
      clientEventKinds: ['invoice.paid'],
    },
    { pluginId: 'off', name: 'Off', available: false, locale: 'hy', eventKinds: [], clientAddressKind: null, clientEventKinds: [] },
  ],
}

/** An empty first page of the delivery history. */
const emptyHistory = { items: [], pageNumber: 1, pageSize: 25, totalPages: 1, totalCount: 0 }

test('an edited channel is saved and a test message shows its outcome', async ({ page }) => {
  const api = await stubApi(page, {
    signedIn: true,
    routes: [
      json(HttpMethod.Get, '/api/admin/notification-channels', channelsDocument),
      json(HttpMethod.Get, '/api/admin/notification-channels/deliveries', emptyHistory),
      { method: HttpMethod.Put, path: '/api/admin/notification-channels/chan', respond: () => ({ status: 204, body: null }) },
      json(HttpMethod.Post, '/api/admin/notification-channels/chan/test', { outcome: 'Failed', reason: 'bad_token' }),
    ],
  })

  await page.goto('/settings/notification-channels')
  await expect(page.getByTestId('notification-channel-chan')).toBeVisible()
  await expect(page.getByTestId('notification-channel-off-hint')).toBeVisible()

  await page.getByTestId('notification-channel-chan-kind-invoice.paid').click()
  await page.getByTestId('notification-channel-chan-save').click()
  await expect.poll(() => api.callsTo(HttpMethod.Put, '/api/admin/notification-channels/chan').length).toBe(1)
  expect(api.callsTo(HttpMethod.Put, '/api/admin/notification-channels/chan')[0]?.body).toEqual({
    locale: 'en',
    eventKinds: ['order.created', 'invoice.paid'],
    clientAddressKind: 'Phone',
    clientEventKinds: ['invoice.paid'],
  })

  await page.getByTestId('notification-channel-chan-test').click()
  await expect(page.getByTestId('notification-channel-chan-result')).toContainText('bad_token')
})

test('without a channel plugin the page points to Plugins', async ({ page }) => {
  await stubApi(page, {
    signedIn: true,
    routes: [
      json(HttpMethod.Get, '/api/admin/notification-channels', { ...channelsDocument, channels: [] }),
      json(HttpMethod.Get, '/api/admin/notification-channels/deliveries', emptyHistory),
    ],
  })

  await page.goto('/settings/notification-channels')

  await expect(page.getByTestId('notification-channels-empty')).toBeVisible()
  await expect(page.getByTestId('notification-channels-plugins-link')).toBeVisible()
})

test('the cards fit a phone without sideways scrolling', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 })
  await stubApi(page, {
    signedIn: true,
    routes: [
      json(HttpMethod.Get, '/api/admin/notification-channels', channelsDocument),
      json(HttpMethod.Get, '/api/admin/notification-channels/deliveries', emptyHistory),
    ],
  })

  await page.goto('/settings/notification-channels')
  await expect(page.getByTestId('notification-channel-chan')).toBeVisible()

  const overflows = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)
  expect(overflows).toBe(false)
})
