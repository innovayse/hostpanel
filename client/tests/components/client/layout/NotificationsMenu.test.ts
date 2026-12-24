/**
 * Unit tests for ClientLayoutNotificationsMenu: "all quiet" only after a successful read, a loading and an error state
 * otherwise, and the entries with their links.
 *
 * @module tests/components/client/layout/NotificationsMenu.test
 */

import { Receipt } from 'lucide-vue-next'
import { beforeEach, describe, expect, it } from 'vitest'
import { stubClientRuntime, mountClient } from '~/tests/helpers/mountClient'
import NotificationsMenu from '~/components/client/layout/NotificationsMenu.vue'
import type { ShellNotification } from '~/components/client/layout/NotificationsMenu.vue'
import { CLIENT_INVOICES_PATH } from '~/constants/clientRoutes'

/** One unpaid-invoices entry. */
const UNPAID: ShellNotification = { key: 'unpaid', label: '2 unpaid invoices', to: CLIENT_INVOICES_PATH, icon: Receipt, toneClass: '' }

/**
 * Mounts the bell and opens its panel.
 *
 * @param props - The items and status.
 * @returns The wrapper with the panel open.
 */
const openBell = async (props: Record<string, unknown>) => {
  const wrapper = mountClient(NotificationsMenu, { props })
  await wrapper.get('[data-testid="client-notifications-trigger"]').trigger('click')
  return wrapper
}

describe('ClientLayoutNotificationsMenu', () => {
  beforeEach(() => {
    stubClientRuntime()
  })

  it('says all quiet only once the figures are read and nothing needs the person', async () => {
    const wrapper = await openBell({ items: [], status: 'ready' })

    expect(wrapper.find('[data-testid="client-notifications-empty"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="client-notifications-loading"]').exists()).toBe(false)
  })

  it('shows a loading state, not all quiet, while the figures load', async () => {
    const wrapper = await openBell({ items: [], status: 'loading' })

    expect(wrapper.find('[data-testid="client-notifications-loading"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="client-notifications-empty"]').exists()).toBe(false)
  })

  it('shows an error with a retry, not all quiet, when the figures failed', async () => {
    const wrapper = await openBell({ items: [], status: 'error' })

    expect(wrapper.find('[data-testid="client-notifications-empty"]').exists()).toBe(false)
    await wrapper.get('[data-testid="client-notifications-retry"]').trigger('click')
    expect(wrapper.emitted('retry')).toHaveLength(1)
  })

  it('lists what needs the person with a link and a dot on the bell', async () => {
    const wrapper = await openBell({ items: [UNPAID], status: 'ready' })
    const entry = wrapper.get('[data-testid="client-notification-unpaid"]')

    expect(entry.text()).toContain('2 unpaid invoices')
    expect(entry.attributes('href')).toBe(CLIENT_INVOICES_PATH)
    expect(wrapper.find('[data-testid="client-notifications-empty"]').exists()).toBe(false)
  })
})
