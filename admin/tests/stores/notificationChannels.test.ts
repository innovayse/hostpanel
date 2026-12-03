/**
 * Tests for the notification channels store: a read fills the channels with the kinds and languages, a save puts one
 * channel and reads everything back, a test returns the outcome, the delivery history is paged, narrowed and retried,
 * and a refusal lands in `error`, `historyError` or `actionError`.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useNotificationChannelsStore } from '@/stores/notificationChannels'
import { NotificationAudience, NotificationClientAddressKind, NotificationDeliveryStatus } from '@/types/notificationChannel'
import type { NotificationChannelsDocument, NotificationDelivery } from '@/types/notificationChannel'
import { callOf, callsOf, json, problem, stubFetch } from '../helpers/fetch'

/** What the API holds. */
const document: NotificationChannelsDocument = {
  kinds: ['order.created', 'invoice.paid'],
  clientKinds: ['invoice.paid'],
  locales: ['en', 'hy'],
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
  ],
}

/** One row of the delivery history. */
const delivery: NotificationDelivery = {
  id: 7,
  pluginId: 'chan',
  kind: 'invoice.paid',
  audience: NotificationAudience.Client,
  clientId: 3,
  locale: 'en',
  text: 'Paid.',
  reference: 'INV-1',
  status: NotificationDeliveryStatus.Failed,
  attempts: 3,
  lastErrorCode: 'bad_token',
  occurredAt: '2026-01-01T10:00:00Z',
  createdAt: '2026-01-01T10:00:01Z',
  nextAttemptAt: '2026-01-01T10:05:00Z',
  completedAt: null,
  canRetry: true,
}

/** A page of the delivery history. */
const historyPage = { items: [delivery], pageNumber: 1, pageSize: 25, totalPages: 2, totalCount: 30 }

beforeEach(() => {
  setActivePinia(createPinia())
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('notificationChannelsStore', () => {
  it('fetchChannels fills the channels, the kinds and the languages', async () => {
    stubFetch(json(document))
    const store = useNotificationChannelsStore()

    await store.fetchChannels()

    expect(store.channels).toEqual(document.channels)
    expect(store.kinds).toEqual(document.kinds)
    expect(store.clientKinds).toEqual(document.clientKinds)
    expect(store.locales).toEqual(document.locales)
    expect(store.loaded).toBe(true)
    expect(store.loading).toBe(false)
  })

  it('fetchChannels shows the API sentence on refusal and stays not loaded', async () => {
    stubFetch(problem('Not allowed.', 403))
    const store = useNotificationChannelsStore()

    await store.fetchChannels()

    expect(store.error).toBe('Not allowed.')
    expect(store.loaded).toBe(false)
  })

  it('save puts the choices and reads the channels back', async () => {
    const next = { ...document, channels: [{ ...document.channels[0], locale: 'hy' }] }
    const mock = stubFetch(new Response(null, { status: 204 }), json(next))
    const store = useNotificationChannelsStore()

    const settings = { locale: 'hy', eventKinds: ['order.created'], clientAddressKind: null, clientEventKinds: [] }
    const saved = await store.save('chan', settings)

    expect(saved).toBe(true)
    expect(store.savingId).toBeNull()
    expect(store.channels[0]?.locale).toBe('hy')
    const [put, get] = callsOf(mock)
    expect(put).toMatchObject({ method: 'PUT', url: '/api/admin/notification-channels/chan', body: settings })
    expect(get).toMatchObject({ method: 'GET', url: '/api/admin/notification-channels' })
  })

  it('save keeps the refusal sentence and reads nothing back', async () => {
    const mock = stubFetch(problem('Unknown language.', 400))
    const store = useNotificationChannelsStore()

    const saved = await store.save('chan', { locale: 'xx', eventKinds: [], clientAddressKind: null, clientEventKinds: [] })

    expect(saved).toBe(false)
    expect(store.actionError).toBe('Unknown language.')
    expect(mock).toHaveBeenCalledTimes(1)
  })

  it('sendTest returns the outcome', async () => {
    const mock = stubFetch(json({ outcome: 'Delivered', reason: null }))
    const store = useNotificationChannelsStore()

    const result = await store.sendTest('chan')

    expect(result).toEqual({ outcome: 'Delivered', reason: null })
    expect(store.testingId).toBeNull()
    expect(callOf(mock)).toMatchObject({ method: 'POST', url: '/api/admin/notification-channels/chan/test' })
  })

  it('sendTest returns null and keeps the sentence when the channel is not found', async () => {
    stubFetch(problem('No such channel.', 404))
    const store = useNotificationChannelsStore()

    expect(await store.sendTest('nope')).toBeNull()
    expect(store.actionError).toBe('No such channel.')
  })

  it('fetchDeliveries fills the page and the total', async () => {
    const mock = stubFetch(json(historyPage))
    const store = useNotificationChannelsStore()

    await store.fetchDeliveries()

    expect(store.deliveries).toEqual([delivery])
    expect(store.totalCount).toBe(30)
    expect(store.historyLoading).toBe(false)
    expect(callOf(mock)).toMatchObject({ method: 'GET', url: '/api/admin/notification-channels/deliveries?page=1&pageSize=25' })
  })

  it('fetchDeliveries keeps the API sentence in historyError on refusal', async () => {
    stubFetch(problem('Not allowed.', 403))
    const store = useNotificationChannelsStore()

    await store.fetchDeliveries()

    expect(store.historyError).toBe('Not allowed.')
    expect(store.deliveries).toEqual([])
  })

  it('setFilters narrows the history and returns to the first page', async () => {
    const mock = stubFetch(json(historyPage), json(historyPage))
    const store = useNotificationChannelsStore()
    await store.setPage(2)

    await store.setFilters('chan', NotificationDeliveryStatus.Failed)

    expect(store.page).toBe(1)
    const [paged, filtered] = callsOf(mock)
    expect(paged?.url).toBe('/api/admin/notification-channels/deliveries?page=2&pageSize=25')
    expect(filtered?.url).toBe('/api/admin/notification-channels/deliveries?page=1&pageSize=25&pluginId=chan&status=Failed')
  })

  it('retryDelivery posts the retry and reads the page back', async () => {
    const mock = stubFetch(new Response(null, { status: 204 }), json(historyPage))
    const store = useNotificationChannelsStore()

    const queued = await store.retryDelivery(7)

    expect(queued).toBe(true)
    expect(store.retryingId).toBeNull()
    const [post, get] = callsOf(mock)
    expect(post).toMatchObject({ method: 'POST', url: '/api/admin/notification-channels/deliveries/7/retry' })
    expect(get).toMatchObject({ method: 'GET' })
    expect(store.deliveries).toEqual([delivery])
  })

  it('retryDelivery keeps the refusal sentence and reads nothing back', async () => {
    const mock = stubFetch(problem('Already queued.', 409))
    const store = useNotificationChannelsStore()

    expect(await store.retryDelivery(7)).toBe(false)
    expect(store.actionError).toBe('Already queued.')
    expect(mock).toHaveBeenCalledTimes(1)
  })
})
