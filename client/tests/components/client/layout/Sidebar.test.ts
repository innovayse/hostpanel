/**
 * Unit tests for ClientLayoutSidebar: the links, the active section, the mobile drawer state and
 * the sign-out button.
 *
 * @module tests/components/client/layout/Sidebar.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { enableAutoUnmount } from '@vue/test-utils'
import { nextTick } from 'vue'
import { Globe, Server } from 'lucide-vue-next'
import { stubAuthRuntime } from '~/tests/helpers/authScreens'
import { mountClient } from '~/tests/helpers/mountClient'
import Sidebar from '~/components/client/layout/Sidebar.vue'
import { CLIENT_DOMAINS_PATH, CLIENT_SERVICES_PATH, clientServiceSetupPath } from '~/constants/clientRoutes'

/** Two links, as the layout would pass after filtering by permission. */
const ITEMS = [
  { to: CLIENT_SERVICES_PATH, label: 'My Services', icon: Server },
  { to: CLIENT_DOMAINS_PATH, label: 'My Domains', icon: Globe }
]

/**
 * Stands in for the route the sidebar highlights from.
 *
 * @param path - Current route path.
 */
const routeAt = (path: string): void => {
  vi.stubGlobal('useRoute', () => ({ params: {}, query: {}, path, fullPath: path, meta: {} }))
}

// Unmounting releases the drawer's scroll lock and key listener between tests.
enableAutoUnmount(afterEach)

describe('ClientLayoutSidebar', () => {
  // The theme toggle and language switcher in the drawer read the real colour mode and settings composables.
  // A reader in Russian: the links and the route both carry the language prefix.
  beforeEach(() => {
    stubAuthRuntime()
    vi.stubGlobal('useLocalePath', () => (path: string) => `/ru${path}`)
  })

  it('renders one link per item', () => {
    routeAt('/')
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: false } })

    expect(wrapper.find('[data-testid="nav-client-services"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="nav-client-domains"]').exists()).toBe(true)
  })

  it('highlights the section the route is inside, including nested pages', () => {
    routeAt(`/ru${clientServiceSetupPath(16)}`)
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: false } })

    expect(wrapper.find('[data-testid="nav-client-services"]').classes()).toContain('bg-primary-500/10')
    expect(wrapper.find('[data-testid="nav-client-domains"]').classes()).not.toContain('bg-primary-500/10')
  })

  it('does not treat a longer sibling path as the same section', () => {
    routeAt('/ru/client/services-archive')
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: false } })

    expect(wrapper.find('[data-testid="nav-client-services"]').classes()).not.toContain('bg-primary-500/10')
  })

  it('slides in when open and out when closed', () => {
    routeAt('/')
    const open = mountClient(Sidebar, { props: { items: ITEMS, open: true } })
    const closed = mountClient(Sidebar, { props: { items: ITEMS, open: false } })

    expect(open.find('[data-testid="client-sidebar"]').classes()).toContain('translate-x-0')
    expect(closed.find('[data-testid="client-sidebar"]').classes()).toContain('-translate-x-full')
  })

  it('takes a closed drawer out of the tab order with inert, and leaves an open drawer and the desktop column reachable', async () => {
    routeAt('/')
    vi.stubGlobal('matchMedia', (query: string) => ({ matches: false, media: query, addEventListener: vi.fn(), removeEventListener: vi.fn() }))
    const closed = mountClient(Sidebar, { props: { items: ITEMS, open: false } })
    const open = mountClient(Sidebar, { props: { items: ITEMS, open: true } })
    await nextTick()

    expect(closed.find('[data-testid="client-sidebar"]').attributes('inert')).toBeDefined()
    expect(open.find('[data-testid="client-sidebar"]').attributes('inert')).toBeUndefined()

    vi.stubGlobal('matchMedia', (query: string) => ({ matches: true, media: query, addEventListener: vi.fn(), removeEventListener: vi.fn() }))
    const desktop = mountClient(Sidebar, { props: { items: ITEMS, open: false } })
    await nextTick()

    expect(desktop.find('[data-testid="client-sidebar"]').attributes('inert')).toBeUndefined()
  })

  it('emits close when a link is followed and when Escape is pressed while open', async () => {
    routeAt('/')
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: true } })

    await wrapper.find('[data-testid="nav-client-services"]').trigger('click')
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))

    expect(wrapper.emitted('close')).toHaveLength(2)
  })

  it('emits signOut from the bottom button', async () => {
    routeAt('/')
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: false } })

    await wrapper.find('[data-testid="client-sign-out"]').trigger('click')

    expect(wrapper.emitted('signOut')).toHaveLength(1)
  })

  it('hides the documentation link when docsUrl is empty', () => {
    vi.stubGlobal('useRuntimeConfig', () => ({ public: { docsUrl: '' } }))
    routeAt('/')
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: false } })

    expect(wrapper.find('[data-testid="client-nav-documentation"]').exists()).toBe(false)
  })

  it('shows the documentation link with the correct href when docsUrl is set', () => {
    vi.stubGlobal('useRuntimeConfig', () => ({ public: { docsUrl: 'https://docs.example.com' } }))
    routeAt('/')
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: false } })

    const link = wrapper.find('[data-testid="client-nav-documentation"]')
    expect(link.exists()).toBe(true)
    expect(link.attributes('href')).toBe('https://docs.example.com')
    expect(link.attributes('rel')).toContain('noopener')
  })

  it('carries the theme and language controls on a phone only, since the top bar hides them there', () => {
    routeAt('/')
    const wrapper = mountClient(Sidebar, { props: { items: ITEMS, open: true } })

    const preferences = wrapper.find('[data-testid="client-sidebar-preferences"]')
    expect(preferences.exists()).toBe(true)
    expect(preferences.classes()).toContain('lg:hidden')
    expect(preferences.find('[data-testid="language-switcher"]').exists()).toBe(true)
  })
})
