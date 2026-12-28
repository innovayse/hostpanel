/**
 * Unit tests for ServiceSidebar: the panel entries, the conditional entries and the events.
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import { grantPermissions } from '~/tests/helpers/grantPermissions'
import { Permission } from '~/types/permission'
import ServiceSidebar from '~/components/client/services/ServiceSidebar.vue'
import { makeClientService as service } from '~/tests/helpers/clientServiceFixture'
import { ServiceStatus } from '~/types/servicestatus'
import { ServiceTab } from '~/types/servicetab'
import { CLIENT_TICKET_NEW_PATH, clientServiceSetupPath } from '~/constants/clientRoutes'

/**
 * Mounts the menu with defaults.
 *
 * @param props - Props to override.
 * @returns The wrapper.
 */
const mountSidebar = (props: Record<string, unknown> = {}) =>
  mountClient(ServiceSidebar, { props: { service: service(), serviceId: '4', activeTab: ServiceTab.Overview, ssoLoading: false, ssoError: '', ...props } })

describe('ServiceSidebar', () => {
  it('marks the active panel', () => {
    const wrapper = mountSidebar({ activeTab: ServiceTab.Password })

    expect(wrapper.find('[data-testid="service-tab-password"]').classes()).toContain('font-medium')
    expect(wrapper.find('[data-testid="service-tab-overview"]').classes()).not.toContain('bg-primary-50')
  })

  it('emits the panel that was clicked', async () => {
    const wrapper = mountSidebar()

    await wrapper.find('[data-testid="service-tab-cancel"]').trigger('click')

    expect(wrapper.emitted('update:activeTab')).toEqual([[ServiceTab.Cancel]])
  })

  it('offers no cancellation on a service that has ended', () => {
    const wrapper = mountSidebar({ service: service({ status: ServiceStatus.Terminated }) })

    expect(wrapper.find('[data-testid="service-tab-cancel"]').exists()).toBe(false)
  })

  it('lists the tabs plugins add after its own, labelled as text, and emits a plugin tab\'s key', async () => {
    const wrapper = mountSidebar({ pluginTabs: [{ key: 'plugin.acme-sites.site', label: '<b>AI site</b>' }] })

    const tab = wrapper.get('[data-testid="service-tab-plugin.acme-sites.site"]')
    expect(tab.text()).toBe('<b>AI site</b>')
    expect(tab.find('b').exists()).toBe(false)
    await tab.trigger('click')
    expect(wrapper.emitted('update:activeTab')?.at(-1)).toEqual(['plugin.acme-sites.site'])
  })

  it('links to a new ticket and, while pending, to the setup', () => {
    const active = mountSidebar()
    const pending = mountSidebar({ service: service({ status: ServiceStatus.Pending }) })

    expect(active.find('[data-testid="service-open-ticket"]').attributes('href')).toBe(CLIENT_TICKET_NEW_PATH)
    expect(active.find('[data-testid="service-nav-setup"]').exists()).toBe(false)
    expect(pending.find('[data-testid="service-nav-setup"]').attributes('href')).toBe(clientServiceSetupPath(4))
  })

  it('does not offer the setup of a pending digital service', () => {
    const wrapper = mountSidebar({ service: service({ status: ServiceStatus.Pending, isDigital: true }) })

    expect(wrapper.find('[data-testid="service-nav-setup"]').exists()).toBe(false)
  })

  it('offers the webmail link only when the server has an address for it', () => {
    const known = mountSidebar()
    const without = mountSidebar({ service: service({ server: { ...service().server!, webmailAddress: null } }) })
    const unknown = mountSidebar({ service: service({ server: null }) })

    expect(known.find('[data-testid="service-link-webmail"]').attributes('href')).toBe('https://srv1.example.net/webmail/')
    expect(without.find('[data-testid="service-link-webmail"]').exists()).toBe(false)
    expect(unknown.find('[data-testid="service-link-webmail"]').exists()).toBe(false)
    expect(unknown.find('[data-testid="service-link-panel"]').exists()).toBe(false)
  })

  it('does not offer the control panel on a terminated service', async () => {
    await grantPermissions(Permission.AllowSingleSignOn)
    const wrapper = mountSidebar({ service: service({ status: ServiceStatus.Terminated }) })

    expect(wrapper.find('[data-testid="service-link-panel"]').exists()).toBe(false)
  })

  it('offers neither the webmail link nor the password and SSH panels on a terminated service', async () => {
    await grantPermissions(Permission.ViewModifyPasswords)
    const wrapper = mountSidebar({ service: service({ status: ServiceStatus.Terminated }) })

    expect(wrapper.find('[data-testid="service-link-webmail"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-tab-password"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-tab-ssh"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-tab-overview"]').exists()).toBe(true)
  })

  it('still offers the webmail link and the password and SSH panels on a suspended service', async () => {
    await grantPermissions(Permission.ViewModifyPasswords)
    const wrapper = mountSidebar({ service: service({ status: ServiceStatus.Suspended }) })

    expect(wrapper.find('[data-testid="service-link-webmail"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-tab-password"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-tab-ssh"]').exists()).toBe(true)
  })

  it('does not offer the control panel on a service without a server even with single sign-on granted', async () => {
    await grantPermissions(Permission.AllowSingleSignOn)
    const wrapper = mountSidebar({ service: service({ server: null }) })

    expect(wrapper.find('[data-testid="service-link-panel"]').exists()).toBe(false)
  })

  it('asks for the control panel and shows the API sentence of a refused sign-in', async () => {
    const wrapper = mountSidebar({ ssoError: 'No answer' })

    await wrapper.find('[data-testid="service-link-panel"]').trigger('click')

    expect(wrapper.emitted('panel')).toHaveLength(1)
    expect(wrapper.find('[data-testid="service-sso-error"]').text()).toBe('No answer')
  })
})

describe('ServiceSidebar panel icon', () => {
  it('shows the icon of the plugin that serves the server, named after the plugin', async () => {
    await grantPermissions(Permission.AllowSingleSignOn)
    const served = { name: 'srv', hostname: 'srv.test', ipAddress: null, webmailAddress: null, panelPlugin: { id: 'acme-panel', name: 'Acme Panel', iconVersion: '1.2.0' } }
    const wrapper = mountSidebar({ service: service({ server: served }) })

    const icon = wrapper.get('[data-testid="service-link-panel"] [data-testid="service-panel-plugin-icon"]')
    expect(icon.attributes('src')).toBe('/api/portal/client/plugins/acme-panel/icon?v=1.2.0')
    expect(icon.attributes('alt')).toBe('Acme Panel')
  })
})

describe('ServiceSidebar permissions', () => {
  it('offers only the overview and the webmail link to a person with no service permission', async () => {
    const wrapper = mountSidebar()
    await grantPermissions(Permission.ViewProductsServices)

    expect(wrapper.find('[data-testid="service-tab-overview"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-tab-password"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-tab-cancel"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-open-ticket"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-link-panel"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-link-webmail"]').exists()).toBe(true)
  })

  it('offers the password panel with ViewModifyPasswords and the control panel with AllowSingleSignOn', async () => {
    const wrapper = mountSidebar()
    await grantPermissions(Permission.ViewProductsServices | Permission.ViewModifyPasswords | Permission.AllowSingleSignOn)

    expect(wrapper.find('[data-testid="service-tab-password"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-link-panel"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-tab-cancel"]').exists()).toBe(false)
  })

  it('offers the plan change to a person with PlaceNewOrders on an active service only', async () => {
    const active = mountSidebar()
    const suspended = mountSidebar({ service: service({ status: ServiceStatus.Suspended }) })
    await grantPermissions(Permission.PlaceNewOrders)

    expect(active.find('[data-testid="service-tab-planChange"]').exists()).toBe(true)
    expect(suspended.find('[data-testid="service-tab-planChange"]').exists()).toBe(false)
  })

  it('offers cancelling and the setup with PlaceNewOrders, and a new ticket with ViewOpenSupportTickets', async () => {
    const wrapper = mountSidebar({ service: service({ status: ServiceStatus.Pending }) })
    await grantPermissions(Permission.PlaceNewOrders | Permission.ViewOpenSupportTickets)

    expect(wrapper.find('[data-testid="service-tab-cancel"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-nav-setup"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-open-ticket"]').exists()).toBe(true)
  })
})
