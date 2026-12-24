/**
 * Unit tests for `layouts/client.vue` against the real auth and client stores: the
 * permission-filtered navigation, the mobile drawer, the identity fetch, signing out and the links plugins add. Nothing of our own is replaced: the identity, the
 * sign-out and the plugin index go through the real stores, API composables and transport to a stub
 * server playing the BFF, and the tests read what it received.
 *
 * @module tests/layouts/client.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ofetch } from 'ofetch'
import { enableAutoUnmount } from '@vue/test-utils'
import { nextTick, ref } from 'vue'
import { storeToRefs } from 'pinia'
import { mountClient } from '~/tests/helpers/mountClient'
import { stubAuthRuntime } from '~/tests/helpers/authScreens'
import { makeClientUser } from '~/tests/helpers/clientUser'
import { startStubServer } from '~/tests/helpers/stubServer'
import type { StubReply, StubServer } from '~/tests/helpers/stubServer'
import { settle } from '~/tests/helpers/settle'

/** The BFF path of the signed-in person's identity. */
const ME_URL = '/api/portal/client/me'

/** The BFF path of the local sign-out. */
const LOGOUT_URL = '/api/portal/auth/logout'

/** The BFF path of the plugin index. */
const PLUGIN_INDEX_URL = '/api/portal/client/plugins/ui'

/** The BFF path of the counts behind the bell and the side menu. */
const SUMMARY_URL = '/api/portal/client/summary'

/** A summary with nothing waiting: every section visible, nothing to act on. */
const QUIET_SUMMARY = { unpaidInvoices: 0, services: 0, servicesAwaitingSetup: 0, domains: 0, domainsExpiringSoon: 0, openTickets: 0 }

const { default: ClientLayout } = await import('~/layouts/client.vue')
const { Permission } = await import('~/types/permission')
const { useAuthStore } = await import('~/stores/auth')
const { useClientStore } = await import('~/stores/client')
const { useCookieConsent } = await import('~/composables/useCookieConsent')
const { usePluginsStore } = await import('~/stores/plugins')
const { default: ClientLayoutSidebar } = await import('~/components/client/layout/Sidebar.vue')
const { default: ClientLayoutNotificationsMenu } = await import('~/components/client/layout/NotificationsMenu.vue')

/** The signed-in person the identity call answers with. */
const ME = makeClientUser({ email: 'ada@example.com', permissions: Permission.All })

// Unmounting releases the drawer's scroll lock and key listener between tests.
enableAutoUnmount(afterEach)

afterEach(async () => {
  await bff.close()
})

/** Runtime configuration of a single-sign-on deployment. */
const SSO_CONFIG = { authMode: 'sso' }

/** The stub playing the BFF's plugin index; empty unless a test gives it plugins. */
let bff: StubServer

/** What the stub answers for the plugin index in the current test. */
let pluginIndex: () => StubReply = () => ({ body: { menus: [], pages: [] } })

/** What the stub answers for the summary in the current test. */
let summary: () => StubReply = () => ({ body: QUIET_SUMMARY })

beforeEach(async () => {
  pluginIndex = () => ({ body: { menus: [], pages: [] } })
  summary = () => ({ body: QUIET_SUMMARY })
  bff = await startStubServer((request) => {
    if (request.url === PLUGIN_INDEX_URL) {
      return pluginIndex()
    }
    if (request.method === 'GET' && request.url === SUMMARY_URL) {
      return summary()
    }
    if (request.method === 'GET' && request.url === ME_URL) {
      return { body: ME }
    }
    if (request.method === 'POST' && request.url === LOGOUT_URL) {
      return { body: {} }
    }
    return { status: 404, body: {} }
  })
  vi.stubGlobal('$fetch', ofetch.create({ baseURL: bff.baseUrl }))

  stubAuthRuntime({ publicConfig: SSO_CONFIG })
  vi.stubGlobal('useAuthStore', useAuthStore)
  vi.stubGlobal('useClientStore', useClientStore)
  vi.stubGlobal('useCookieConsent', useCookieConsent)
  vi.stubGlobal('storeToRefs', storeToRefs)
})

/**
 * How many requests the stub received for one endpoint.
 *
 * @param method - The HTTP method.
 * @param url - The path, query included.
 * @returns The count.
 */
const callsTo = (method: string, url: string): number =>
  bff.requests.filter(request => request.method === method && request.url === url).length

/**
 * Mounts the layout with a page in its slot and waits for the identity fetch.
 *
 * @returns The wrapper.
 */
const mountLayout = async () => {
  const wrapper = mountClient(ClientLayout, { slots: { default: 'page content' } })
  await settle()
  return wrapper
}

describe('client layout', () => {
  describe('workspace page', () => {
    it.each(['ru', 'hy'])('hides the side menu on a workspace page under the %s prefix', async (language) => {
      const wrapper = await mountAt(`/${language}${PAGE_PATH}`, 'workspace')

      expect(wrapper.get('[data-testid="client-sidebar"]').classes()).toContain('lg:hidden')
    })

    /** The address of the workspace page these tests hold in the store. */
    const PAGE_PATH = '/apps/acme/sites/7'

    /**
     * Mounts the layout at an address with a plugin page in the store.
     *
     * @param path - The address on screen.
     * @param layout - The page's layout.
     * @returns The wrapper.
     */
    const mountAt = async (path: string, layout: string) => {
      vi.stubGlobal('useRoute', () => ({ params: path.includes('/apps/acme/') ? { plugin: 'acme' } : {}, query: {}, path, fullPath: path, meta: {} }))
      const wrapper = await mountLayout()
      usePluginsStore().page = {
        pluginId: 'acme', id: 'sites', path: '/sites/{id}', title: 'Sites', view: { schema: 1, blocks: [] },
        externalOrigins: [], layout, frameOrigins: [],
      } as never
      await nextTick()
      return wrapper
    }

    it('drops the gutter and hides the side menu on a wide screen', async () => {
      const wrapper = await mountAt(PAGE_PATH, 'workspace')

      expect(wrapper.get('main > div').classes()).not.toContain('p-4')
      expect(wrapper.get('main > div').classes()).toContain('flex-1')
      expect(wrapper.findComponent(ClientLayoutSidebar).classes()).toContain('lg:hidden')
    })

    it('keeps the usual frame for a standard page', async () => {
      const wrapper = await mountAt(PAGE_PATH, 'standard')

      expect(wrapper.get('main > div').classes()).toContain('p-4')
      expect(wrapper.findComponent(ClientLayoutSidebar).classes()).not.toContain('lg:hidden')
    })

    it('keeps the usual frame once the reader left the page the store still holds', async () => {
      const wrapper = await mountAt('/dashboard', 'workspace')

      expect(wrapper.get('main > div').classes()).toContain('p-4')
      expect(wrapper.findComponent(ClientLayoutSidebar).classes()).not.toContain('lg:hidden')
    })
  })

  it('mounts the cookie banner inside the client area', async () => {
    const wrapper = await mountLayout()

    expect(wrapper.find('[data-testid="cookie-banner"]').exists()).toBe(true)
  })

  it('renders the page in its slot', async () => {
    const wrapper = await mountLayout()

    expect(wrapper.text()).toContain('page content')
  })

  it('sets its own text colour for both themes instead of inheriting the body colour', async () => {
    const wrapper = await mountLayout()

    // The body keeps the dark page colour and white text outside the aurora template, so a
    // child that inherits (the sidebar brand) was white on the white light-mode sidebar.
    const classes = wrapper.find('[data-testid="client-layout"]').classes()
    expect(classes).toContain('text-text-primary')
  })

  it('fetches the identity once and greets the person by name', async () => {
    const wrapper = await mountLayout()

    expect(callsTo('GET', ME_URL)).toBe(1)
    expect(wrapper.find('[data-testid="client-topbar-name"]').text()).toBe('Ada Lovelace')
  })

  it('shows every link to a person with all permissions, without the auth store ever loading its user', async () => {
    const wrapper = await mountLayout()

    expect(useAuthStore().user).toBeNull()

    for (const id of ['dashboard', 'services', 'my-domains', 'invoices', 'credit-notes', 'tickets', 'account']) {
      expect(wrapper.find(`[data-testid="nav-${id}"]`).exists()).toBe(true)
    }
    expect(wrapper.find('[data-testid="nav-announcements"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="nav-knowledgebase"]').exists()).toBe(true)
  })

  it('shows every link while the identity has not loaded yet, then narrows them to the permissions', async () => {
    bff.respondWith((request) => {
      if (request.method === 'GET' && request.url === ME_URL) {
        return { hold: true }
      }
      return { body: { menus: [], pages: [] } }
    })
    const wrapper = await mountLayout()

    expect(useClientStore().user).toBeNull()
    for (const id of ['dashboard', 'services', 'my-domains', 'invoices', 'credit-notes', 'tickets', 'account']) {
      expect(wrapper.find(`[data-testid="nav-${id}"]`).exists()).toBe(true)
    }

    useClientStore().user = { ...ME, permissions: Permission.ViewDomains } as never
    await nextTick()

    expect(wrapper.find('[data-testid="nav-services"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="nav-my-domains"]').exists()).toBe(true)
  })

  it('hides the sections a person has no permission for', async () => {
    const wrapper = await mountLayout()
    useClientStore().user = { ...ME, permissions: Permission.ViewDomains } as never
    await nextTick()

    expect(wrapper.find('[data-testid="nav-my-domains"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="nav-services"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="nav-invoices"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="nav-dashboard"]').exists()).toBe(true)
  })

  it('keeps every link for a person who acts for no account yet, by the same rule as the actions', async () => {
    const wrapper = await mountLayout()
    useClientStore().user = { ...ME, permissions: Permission.None, actsForAccount: false } as never
    await nextTick()

    expect(wrapper.find('[data-testid="nav-services"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="nav-invoices"]').exists()).toBe(true)
  })

  it('reads the plugin index once, with the identity', async () => {
    await mountLayout()

    expect(bff.requests.filter(request => request.url === '/api/portal/client/plugins/ui')).toHaveLength(1)
  })

  it('reads the plugin index again when the reader switches language, so the plugin labels follow', async () => {
    /** The reader language; switched to prove the plugin index is read again. */
    const locale = ref('en')
    const stoodInI18n = useI18n()
    vi.stubGlobal('useI18n', () => ({ ...stoodInI18n, locale }))
    await mountLayout()
    expect(callsTo('GET', PLUGIN_INDEX_URL)).toBe(1)

    locale.value = 'ru'
    await settle()

    expect(callsTo('GET', PLUGIN_INDEX_URL)).toBe(2)
  })

  it('lists the plugin pages the API offers this person before the account link, labelled as the API sent them', async () => {
    pluginIndex = () => ({
      body: {
        menus: [
          { pluginId: 'acme-sites', id: 'sites', label: 'Իմ կայքերը', page: 'sites', icon: 'globe', order: 2 },
          { pluginId: 'acme-mail', id: 'inbox', label: 'Mail', page: 'inbox', icon: null, order: 1 },
        ],
        pages: [
          { pluginId: 'acme-sites', id: 'sites', path: '/sites', title: 'Իմ կայքերը' },
          { pluginId: 'acme-mail', id: 'inbox', path: '/inbox', title: 'Mail' },
        ],
      },
    })
    const wrapper = await mountLayout()

    const links = wrapper.findAll('[data-testid="client-sidebar"] a').map(link => link.attributes('data-testid'))
    const account = links.indexOf('nav-account')
    expect(links.slice(account - 2, account)).toEqual(['nav-apps-acme-mail-inbox', 'nav-apps-acme-sites-sites'])
    expect(wrapper.get('[data-testid="nav-apps-acme-sites-sites"]').text()).toBe('Իմ կայքերը')
    expect(wrapper.get('[data-testid="nav-apps-acme-sites-sites"]').attributes('href')).toBe('/apps/acme-sites/sites')
  })

  it('links no page that needs values the menu cannot give', async () => {
    pluginIndex = () => ({
      body: {
        menus: [{ pluginId: 'acme-sites', id: 'site', label: 'One site', page: 'site', icon: null, order: 1 }],
        pages: [{ pluginId: 'acme-sites', id: 'site', path: '/sites/{siteId}', title: 'One site' }],
      },
    })
    const wrapper = await mountLayout()

    expect(wrapper.find('[data-testid^="nav-apps-"]').exists()).toBe(false)
  })

  it('renders a plugin label as text, never as markup', async () => {
    pluginIndex = () => ({
      body: {
        menus: [{ pluginId: 'acme-sites', id: 'sites', label: '<img src=x onerror="alert(1)">', page: 'sites', icon: null, order: 1 }],
        pages: [{ pluginId: 'acme-sites', id: 'sites', path: '/sites', title: 'Sites' }],
      },
    })
    const wrapper = await mountLayout()

    const link = wrapper.get('[data-testid="nav-apps-acme-sites-sites"]')
    expect(link.find('img').exists()).toBe(false)
    expect(link.text()).toBe('<img src=x onerror="alert(1)">')
  })

  it('shows no plugin link, and every portal link, when the plugin index is refused', async () => {
    pluginIndex = () => ({ status: 404, body: { statusMessage: 'No client.', data: { code: 'CLIENT_PROFILE_NOT_FOUND' } } })
    const wrapper = await mountLayout()

    expect(wrapper.find('[data-testid^="nav-apps-"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="nav-account"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="client-topbar-name"]').text()).toBe('Ada Lovelace')
  })

  it('opens the mobile drawer with the menu button and closes it from the backdrop', async () => {
    const wrapper = await mountLayout()
    expect(wrapper.find('[data-testid="client-sidebar-backdrop"]').exists()).toBe(false)

    await wrapper.find('[data-testid="client-menu-toggle"]').trigger('click')
    expect(wrapper.find('[data-testid="client-sidebar"]').classes()).toContain('translate-x-0')
    expect(wrapper.find('[data-testid="client-sidebar-backdrop"]').exists()).toBe(true)

    await wrapper.find('[data-testid="client-sidebar-backdrop"]').trigger('click')
    expect(wrapper.find('[data-testid="client-sidebar"]').classes()).toContain('-translate-x-full')
  })

  it('opens one drawer below the top bar, with no brand of its own and no close control', async () => {
    const wrapper = await mountLayout()
    await wrapper.find('[data-testid="client-menu-toggle"]').trigger('click')

    const classes = wrapper.find('[data-testid="client-sidebar"]').classes()
    expect(classes).toContain('absolute')
    expect(classes).not.toContain('fixed')
    expect(wrapper.find('[data-testid="client-sidebar-backdrop"]').classes()).toContain('absolute')
    // The brand lives in the top bar only; the drawer starts with the menu.
    expect(wrapper.find('[data-testid="client-sidebar-brand"]').exists()).toBe(false)
    expect(wrapper.findAll('[data-testid="client-topbar-brand"]')).toHaveLength(1)
    expect(wrapper.find('[data-testid="client-sidebar-close"]').exists()).toBe(false)
  })

  it('closes the drawer on Escape, locks the page scroll while open and returns focus to the menu button', async () => {
    const wrapper = mountClient(ClientLayout, { slots: { default: 'page content' }, attachToBody: true })
    await settle()
    const toggle = wrapper.find('[data-testid="client-menu-toggle"]')
      ; (toggle.element as HTMLElement).focus()

    await toggle.trigger('click')
    await settle()
    expect(document.body.classList.contains('overflow-hidden')).toBe(true)
    expect(wrapper.find('[data-testid="client-sidebar"]').element.contains(document.activeElement)).toBe(true)

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))
    await nextTick()

    expect(wrapper.find('[data-testid="client-sidebar"]').classes()).toContain('-translate-x-full')
    expect(document.body.classList.contains('overflow-hidden')).toBe(false)
    expect(document.activeElement).toBe(toggle.element)
  })

  it('closes the drawer when a link is followed', async () => {
    const wrapper = await mountLayout()
    await wrapper.find('[data-testid="client-menu-toggle"]').trigger('click')

    await wrapper.find('[data-testid="nav-dashboard"]').trigger('click')

    expect(wrapper.find('[data-testid="client-sidebar-backdrop"]').exists()).toBe(false)
  })

  describe('counts from the summary', () => {
    it('reads the summary once on mount, whatever page is open', async () => {
      await mountLayout()

      expect(callsTo('GET', SUMMARY_URL)).toBe(1)
    })

    it('shows the badges and the bell items from the summary, without any page loading a list', async () => {
      summary = () => ({ body: { unpaidInvoices: 2, services: 5, servicesAwaitingSetup: 1, domains: 3, domainsExpiringSoon: 1, openTickets: 4 } })
      const wrapper = await mountLayout()

      // No page loaded a list: the counts can only come from the summary.
      expect(callsTo('GET', '/api/portal/client/invoices')).toBe(0)
      expect(callsTo('GET', '/api/portal/client/services')).toBe(0)

      expect(wrapper.get('[data-testid="nav-invoices"]').text()).toContain('2')
      expect(wrapper.get('[data-testid="nav-services"]').text()).toContain('5')
      expect(wrapper.get('[data-testid="nav-my-domains"]').text()).toContain('3')
      expect(wrapper.get('[data-testid="nav-tickets"]').text()).toContain('4')
      const bell = wrapper.getComponent(ClientLayoutNotificationsMenu)
      expect(bell.props('status')).toBe('ready')
      expect((bell.props('items') as { key: string }[]).map(item => item.key)).toEqual(['unpaid', 'setup', 'expiring', 'tickets'])
    })

    it('leaves the bell empty and ready when the summary has nothing waiting', async () => {
      const wrapper = await mountLayout()

      const bell = wrapper.getComponent(ClientLayoutNotificationsMenu)
      expect(bell.props('status')).toBe('ready')
      expect(bell.props('items')).toEqual([])
    })

    it('marks the bell failed, not quiet, when the summary cannot be read, and reads it again on retry', async () => {
      summary = () => ({ status: 500, body: {} })
      const wrapper = await mountLayout()

      const bell = wrapper.getComponent(ClientLayoutNotificationsMenu)
      expect(bell.props('status')).toBe('error')
      await wrapper.get('[data-testid="client-notifications-trigger"]').trigger('click')
      expect(wrapper.find('[data-testid="client-notifications-empty"]').exists()).toBe(false)
      expect(wrapper.find('[data-testid="client-notifications-retry"]').exists()).toBe(true)

      // The fetch client may retry a failed GET on its own, so count the calls the retry adds.
      const before = callsTo('GET', SUMMARY_URL)
      summary = () => ({ body: { ...QUIET_SUMMARY, unpaidInvoices: 1 } })
      bell.vm.$emit('retry')
      await settle()

      expect(callsTo('GET', SUMMARY_URL)).toBe(before + 1)
      expect(bell.props('status')).toBe('ready')
      expect((bell.props('items') as { key: string }[]).map(item => item.key)).toEqual(['unpaid'])
    })

    it('keeps the bell loading while the summary is on its way', async () => {
      summary = () => ({ hold: true })
      const wrapper = await mountLayout()

      expect(wrapper.getComponent(ClientLayoutNotificationsMenu).props('status')).toBe('loading')
      await wrapper.get('[data-testid="client-notifications-trigger"]').trigger('click')
      expect(wrapper.find('[data-testid="client-notifications-loading"]').exists()).toBe(true)
      expect(wrapper.find('[data-testid="client-notifications-empty"]').exists()).toBe(false)
    })
  })

  it('signs out through the auth store and returns to the sign-in page', async () => {
    const wrapper = await mountLayout()

    await wrapper.find('[data-testid="client-sign-out"]').trigger('click')
    await settle()

    expect(callsTo('POST', LOGOUT_URL)).toBe(1)
    expect(navigateTo).toHaveBeenCalledWith('/login')
  })
})

describe('client layout account menu', () => {
  beforeEach(() => {
    stubAuthRuntime({ publicConfig: { authMode: 'local' } })
  })

  it('draws its own account menu with the initials of the signed-in person', async () => {
    const wrapper = await mountLayout()

    expect(wrapper.find('[data-testid="client-account-trigger"]').text()).toBe('AL')
  })

  it('offers the name, the e-mail and the permitted links in the menu', async () => {
    const wrapper = await mountLayout()
    useClientStore().user = { ...ME, permissions: Permission.ViewDomains } as never
    await nextTick()
    await wrapper.find('[data-testid="client-account-trigger"]').trigger('click')

    expect(wrapper.find('[data-testid="client-account-name"]').text()).toBe('Ada Lovelace')
    expect(wrapper.find('[data-testid="client-account-email"]').text()).toBe('ada@example.com')
    expect(wrapper.find('[data-testid="client-account-link-/my-domains"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="client-account-link-/invoices"]').exists()).toBe(false)
  })

  it('signs out from the menu', async () => {
    const wrapper = await mountLayout()
    await wrapper.find('[data-testid="client-account-trigger"]').trigger('click')

    await wrapper.find('[data-testid="client-account-sign-out"]').trigger('click')
    await settle()

    expect(callsTo('POST', LOGOUT_URL)).toBe(1)
    expect(navigateTo).toHaveBeenCalledWith('/login')
  })
})
