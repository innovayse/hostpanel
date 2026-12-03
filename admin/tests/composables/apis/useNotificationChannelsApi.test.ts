/**
 * Tests for the notification channels API composable: every endpoint through the real `useApi` transport with `fetch`
 * stubbed, checking the URL, the verb and the body each function sends.
 */

import { afterEach, describe, expect, it, vi } from 'vitest'
import { useNotificationChannelsApi } from '@/composables/apis/useNotificationChannelsApi'
import { NotificationClientAddressKind, NotificationDeliveryStatus } from '@/types/notificationChannel'
import { callOf, json, stubFetch } from '../../helpers/fetch'

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('useNotificationChannelsApi', () => {
  it('list reads the channels document', async () => {
    const document = { kinds: ['order.created'], clientKinds: ['invoice.paid'], locales: ['en'], channels: [] }
    const mock = stubFetch(json(document))

    const result = await useNotificationChannelsApi().list()

    expect(result).toEqual(document)
    expect(callOf(mock)).toMatchObject({ method: 'GET', url: '/api/admin/notification-channels' })
  })

  it('update puts the language, the kinds and the client choices to the channel', async () => {
    const mock = stubFetch(new Response(null, { status: 204 }))

    await useNotificationChannelsApi().update('chat plugin', {
      locale: 'hy',
      eventKinds: ['invoice.paid'],
      clientAddressKind: NotificationClientAddressKind.Phone,
      clientEventKinds: ['invoice.overdue'],
    })

    expect(callOf(mock)).toMatchObject({
      method: 'PUT',
      url: '/api/admin/notification-channels/chat%20plugin',
      body: { locale: 'hy', eventKinds: ['invoice.paid'], clientAddressKind: 'Phone', clientEventKinds: ['invoice.overdue'] },
    })
  })

  it('sendTest posts to the test endpoint and returns the outcome', async () => {
    const mock = stubFetch(json({ outcome: 'Failed', reason: 'bad_token' }))

    const result = await useNotificationChannelsApi().sendTest('chan')

    expect(result).toEqual({ outcome: 'Failed', reason: 'bad_token' })
    expect(callOf(mock)).toMatchObject({ method: 'POST', url: '/api/admin/notification-channels/chan/test' })
  })

  it('listDeliveries reads a page with the channel and status filters', async () => {
    const page = { items: [], pageNumber: 2, pageSize: 25, totalPages: 2, totalCount: 30 }
    const mock = stubFetch(json(page))

    const result = await useNotificationChannelsApi().listDeliveries({
      page: 2,
      pageSize: 25,
      pluginId: 'chan',
      status: NotificationDeliveryStatus.Failed,
    })

    expect(result).toEqual(page)
    expect(callOf(mock)).toMatchObject({
      method: 'GET',
      url: '/api/admin/notification-channels/deliveries?page=2&pageSize=25&pluginId=chan&status=Failed',
    })
  })

  it('listDeliveries leaves out the filters that are not set', async () => {
    const mock = stubFetch(json({ items: [], pageNumber: 1, pageSize: 25, totalPages: 1, totalCount: 0 }))

    await useNotificationChannelsApi().listDeliveries({ page: 1, pageSize: 25 })

    expect(callOf(mock)).toMatchObject({ method: 'GET', url: '/api/admin/notification-channels/deliveries?page=1&pageSize=25' })
  })

  it('retryDelivery posts to the retry endpoint of the delivery', async () => {
    const mock = stubFetch(new Response(null, { status: 204 }))

    await useNotificationChannelsApi().retryDelivery(7)

    expect(callOf(mock)).toMatchObject({ method: 'POST', url: '/api/admin/notification-channels/deliveries/7/retry' })
  })
})
