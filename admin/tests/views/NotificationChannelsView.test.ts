/**
 * Tests for NotificationChannelsView: a card per channel with its language and ticked events, a hint for a channel
 * that is not available, the empty state that points to Plugins, a save that sends the draft, a test message that
 * shows how the delivery ended, the client choices of a card, and the delivery history (rows, the placeholder for a
 * message that is not kept, filters, and a retry only where it is allowed).
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import NotificationChannelsView from '@/views/NotificationChannelsView.vue'
import { NotificationAudience, NotificationClientAddressKind, NotificationDeliveryStatus } from '@/types/notificationChannel'
import type { NotificationChannelsDocument, NotificationDelivery } from '@/types/notificationChannel'
import { json } from '../helpers/fetch'
import { mountScreen } from '../helpers/mount'
import { requestsOf, stubRouteTable } from '../helpers/routes'
import { pickOption } from '../helpers/select'
import { toastMessages } from '../helpers/toasts'

/** What the API holds: one ready channel that reaches clients by phone and one that is off. */
const document: NotificationChannelsDocument = {
  kinds: ['order.created', 'invoice.paid'],
  clientKinds: ['invoice.paid', 'ticket.staff_replied'],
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
    { pluginId: 'off', name: 'Off', available: false, locale: 'hy', eventKinds: [], clientAddressKind: null, clientEventKinds: [] },
  ],
}

/** A failed delivery that may be retried. */
const failed: NotificationDelivery = {
  id: 1,
  pluginId: 'chan',
  kind: 'invoice.paid',
  audience: NotificationAudience.Client,
  clientId: 4,
  locale: 'en',
  text: 'Invoice 12 was paid.',
  reference: 'INV-12',
  status: NotificationDeliveryStatus.Failed,
  attempts: 3,
  lastErrorCode: 'bad_token',
  occurredAt: '2026-01-01T10:00:00Z',
  createdAt: '2026-01-01T10:00:01Z',
  nextAttemptAt: '2026-01-01T10:05:00Z',
  completedAt: '2026-01-01T10:06:00Z',
  canRetry: true,
}

/** A delivered website enquiry: its text is not kept and it cannot be retried. */
const enquiry: NotificationDelivery = {
  ...failed,
  id: 2,
  kind: 'contact.message',
  audience: NotificationAudience.Staff,
  clientId: null,
  text: null,
  reference: null,
  status: NotificationDeliveryStatus.Delivered,
  attempts: 1,
  lastErrorCode: null,
  canRetry: false,
}

/** The first page of the delivery history. */
const history = { items: [failed, enquiry], pageNumber: 1, pageSize: 25, totalPages: 1, totalCount: 2 }

/** The routes every test needs: the channels and the history. */
const baseRoutes = {
  'GET /admin/notification-channels': () => json(document),
  'GET /admin/notification-channels/deliveries': () => json(history),
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('NotificationChannelsView', () => {
  it('draws a card per channel with its events ticked as stored', async () => {
    stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    expect(wrapper.find('[data-testid="notification-channel-chan"]').exists()).toBe(true)
    expect(wrapper.get('[data-testid="notification-channel-chan-kind-order.created"] [role="checkbox"]').attributes('aria-checked')).toBe('true')
    expect(wrapper.get('[data-testid="notification-channel-chan-kind-invoice.paid"] [role="checkbox"]').attributes('aria-checked')).toBe('false')
    expect(wrapper.text()).toContain('New order')
  })

  it('hints at Integrations for a channel that is not available, and only for it', async () => {
    stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    expect(wrapper.find('[data-testid="notification-channel-off-hint"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="notification-channel-chan-hint"]').exists()).toBe(false)
  })

  it('explains that a channel plugin must be installed when there is none', async () => {
    stubRouteTable({ ...baseRoutes, 'GET /admin/notification-channels': () => json({ ...document, channels: [] }) })
    const { wrapper } = await mountScreen(NotificationChannelsView)

    expect(wrapper.get('[data-testid="notification-channels-empty"]').text()).toContain('Install a notification channel plugin')
    expect(wrapper.find('[data-testid="notification-channels-plugins-link"]').exists()).toBe(true)
  })

  it('saves the edited events and reads the channels back', async () => {
    const mock = stubRouteTable({
      ...baseRoutes,
      'PUT /admin/notification-channels/chan': () => new Response(null, { status: 204 }),
    })
    const { wrapper } = await mountScreen(NotificationChannelsView)

    expect(wrapper.get('[data-testid="notification-channel-chan-save"]').attributes('disabled')).toBeDefined()
    await wrapper.get('[data-testid="notification-channel-chan-kind-invoice.paid"] [role="checkbox"]').trigger('click')
    await wrapper.get('[data-testid="notification-channel-chan-save"]').trigger('click')
    await flushPromises()

    const put = mock.mock.calls.find(([, init]) => (init as RequestInit | undefined)?.method === 'PUT')
    expect(JSON.parse(String((put?.[1] as RequestInit | undefined)?.body))).toEqual({
      locale: 'en',
      eventKinds: ['order.created', 'invoice.paid'],
      clientAddressKind: 'Phone',
      clientEventKinds: ['invoice.paid'],
    })
    expect(requestsOf(mock).filter((line) => line === 'GET /admin/notification-channels')).toHaveLength(2)
  })

  it('shows the outcome of a test message with its reason', async () => {
    stubRouteTable({
      ...baseRoutes,
      'POST /admin/notification-channels/chan/test': () => json({ outcome: 'Failed', reason: 'bad_token' }),
    })
    const { wrapper } = await mountScreen(NotificationChannelsView)

    await wrapper.get('[data-testid="notification-channel-chan-test"]').trigger('click')
    await flushPromises()

    const result = wrapper.get('[data-testid="notification-channel-chan-result"]')
    expect(result.text()).toContain('The channel refused the message.')
    expect(result.get('code').text()).toBe('bad_token')
  })

  it('stacks the cards in one column on a phone and sets two from the tablet width up', async () => {
    stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    const classes = wrapper.get('[data-testid="notification-channels-list"]').classes()
    expect(classes).toContain('grid-cols-1')
    expect(classes).toContain('md:grid-cols-2')
  })

  it('ticks the client events as stored and locks them for a channel that reaches no client', async () => {
    stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    expect(wrapper.get('[data-testid="notification-channel-chan-clients"]').text()).toContain('opt in')
    expect(wrapper.get('[data-testid="notification-channel-chan-client-kind-invoice.paid"] [role="checkbox"]').attributes('aria-checked')).toBe('true')
    expect(wrapper.get('[data-testid="notification-channel-chan-client-kind-ticket.staff_replied"] [role="checkbox"]').attributes('aria-checked')).toBe('false')
    expect(wrapper.get('[data-testid="notification-channel-chan-client-kind-invoice.paid"] [role="checkbox"]').attributes('disabled')).toBeUndefined()
    expect(wrapper.get('[data-testid="notification-channel-off-client-kind-invoice.paid"] [role="checkbox"]').attributes('disabled')).toBeDefined()
  })

  it('saves the chosen client address kind and client events', async () => {
    const mock = stubRouteTable({ ...baseRoutes, 'PUT /admin/notification-channels/off': () => new Response(null, { status: 204 }) })
    const { wrapper } = await mountScreen(NotificationChannelsView)

    await pickOption(wrapper, 'notification-channel-off-client-address', 'E-mail')
    await wrapper.get('[data-testid="notification-channel-off-client-kind-ticket.staff_replied"] [role="checkbox"]').trigger('click')
    await wrapper.get('[data-testid="notification-channel-off-save"]').trigger('click')
    await flushPromises()

    const put = mock.mock.calls.find(([, init]) => (init as RequestInit | undefined)?.method === 'PUT')
    expect(JSON.parse(String((put?.[1] as RequestInit | undefined)?.body))).toEqual({
      locale: 'hy',
      eventKinds: [],
      clientAddressKind: 'Email',
      clientEventKinds: ['ticket.staff_replied'],
    })
  })

  it('lists the delivery history with its status, error and text', async () => {
    stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    const row = wrapper.get('[data-testid="notification-delivery-1"]')
    expect(row.text()).toContain('Invoice paid')
    expect(row.text()).toContain('Chan')
    expect(row.text()).toContain('INV-12')
    expect(row.text()).toContain('bad_token')
    expect(wrapper.get('[data-testid="notification-delivery-1-status"]').text()).toBe('Failed')
    expect(wrapper.get('[data-testid="notification-delivery-1-text"]').text()).toBe('Invoice 12 was paid.')
  })

  it('shows a neutral placeholder instead of the text of a message that is not kept', async () => {
    stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    expect(wrapper.get('[data-testid="notification-delivery-2-text"]').text()).toBe('Not kept')
  })

  it('offers a retry only on the rows that can be retried', async () => {
    stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    expect(wrapper.find('[data-testid="notification-delivery-1-retry"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="notification-delivery-2-retry"]').exists()).toBe(false)
  })

  it('queues a delivery again, reads the page back and tells it in a toast', async () => {
    const mock = stubRouteTable({
      ...baseRoutes,
      'POST /admin/notification-channels/deliveries/1/retry': () => new Response(null, { status: 204 }),
    })
    const { wrapper } = await mountScreen(NotificationChannelsView)

    await wrapper.get('[data-testid="notification-delivery-1-retry"]').trigger('click')
    await flushPromises()

    const lines = requestsOf(mock)
    expect(lines).toContain('POST /admin/notification-channels/deliveries/1/retry')
    expect(lines.filter((line) => line.startsWith('GET /admin/notification-channels/deliveries'))).toHaveLength(2)
    expect(toastMessages()).toContain('The message was queued again.')
  })

  it('shows the refusal of a retry in a toast', async () => {
    stubRouteTable({
      ...baseRoutes,
      'POST /admin/notification-channels/deliveries/1/retry': () =>
        json({ type: 'NOTIFICATION_DELIVERY_RETRY_CONFLICT', title: 'Conflict', status: 409, detail: 'Already queued.' }, 409),
    })
    const { wrapper } = await mountScreen(NotificationChannelsView)

    await wrapper.get('[data-testid="notification-delivery-1-retry"]').trigger('click')
    await flushPromises()

    expect(toastMessages()).toContain('Already queued.')
  })

  it('narrows the history by channel and status', async () => {
    const mock = stubRouteTable(baseRoutes)
    const { wrapper } = await mountScreen(NotificationChannelsView)

    await pickOption(wrapper, 'notification-history-filter-channel', 'Chan')
    await flushPromises()
    await pickOption(wrapper, 'notification-history-filter-status', 'Failed')
    await flushPromises()

    expect(requestsOf(mock)).toContain('GET /admin/notification-channels/deliveries?page=1&pageSize=25&pluginId=chan&status=Failed')
  })
})
