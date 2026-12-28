/**
 * Unit tests for ServiceHeader: the title block, the control-panel button's conditions and its event.
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import { grantPermissions } from '~/tests/helpers/grantPermissions'
import { Permission } from '~/types/permission'
import ServiceHeader from '~/components/client/services/ServiceHeader.vue'
import { makeClientService as service } from '~/tests/helpers/clientServiceFixture'
import { ServiceStatus } from '~/types/servicestatus'

describe('ServiceHeader', () => {
  it('titles the hero with the domain and names the plan and the server under it', () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service(), ssoLoading: false } })

    expect(wrapper.find('h1').text()).toBe('example.com')
    expect(wrapper.find('[data-testid="service-header-plan"]').text()).toBe('Starter · srv1')
  })

  it('titles the hero with the plan and says there is no domain when the service has none', () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service({ domain: null }), ssoLoading: false } })

    expect(wrapper.find('h1').text()).toBe('Starter')
    expect(wrapper.text()).toContain('client.dashboard.noDomain')
    expect(wrapper.find('[data-testid="service-hero-website"]').exists()).toBe(false)
  })

  it('links the website of a service with a domain', () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service(), ssoLoading: false } })

    expect(wrapper.get('[data-testid="service-hero-website"]').attributes('href')).toBe('https://example.com')
  })

  it('pulses the status dot only while the service is active', () => {
    const active = mountClient(ServiceHeader, { props: { service: service(), ssoLoading: false } })
    const suspended = mountClient(ServiceHeader, { props: { service: service({ status: ServiceStatus.Suspended }), ssoLoading: false } })

    expect(active.find('[data-testid="ui-live-dot"] .animate-ping').exists()).toBe(true)
    expect(suspended.find('[data-testid="ui-live-dot"] .animate-ping').exists()).toBe(false)
  })

  it('lists the IP, the login, the nameservers and the next charge, each copyable but the charge', () => {
    const wrapper = mountClient(ServiceHeader, {
      props: { service: service(), ssoLoading: false, nameservers: ['ns1.example.net', 'ns2.example.net'] },
    })

    expect(wrapper.get('[data-testid="service-fact-ip"]').text()).toContain('10.0.0.1')
    expect(wrapper.get('[data-testid="service-fact-username"]').text()).toContain('webmstr')
    expect(wrapper.get('[data-testid="service-fact-nameservers"]').text()).toContain('ns2.example.net')
    expect(wrapper.get('[data-testid="service-fact-next-due"]').text()).toContain('Dec 1, 2026')
    expect(wrapper.find('[data-testid="service-copy-ip"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-copy-username"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-copy-nameservers"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-copy-next-due"]').exists()).toBe(false)
  })

  it('leaves out the facts the service does not carry', () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service({ server: null, username: null }), ssoLoading: false } })

    expect(wrapper.find('[data-testid="service-fact-ip"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-fact-username"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-fact-nameservers"]').exists()).toBe(false)
  })

  it('offers the control-panel button for an active service on a known server', () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service(), ssoLoading: false } })

    expect(wrapper.find('[data-testid="service-panel-login"]').exists()).toBe(true)
  })

  it.each([
    [{ status: ServiceStatus.Suspended }],
    [{ server: null }],
  ])('hides the control-panel button for %j', (overrides) => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service(overrides), ssoLoading: false } })

    expect(wrapper.find('[data-testid="service-panel-login"]').exists()).toBe(false)
  })

  it('asks for the control panel when the button is clicked', async () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service(), ssoLoading: false } })

    await wrapper.find('[data-testid="service-panel-login"]').trigger('click')

    expect(wrapper.emitted('panel')).toHaveLength(1)
  })
})

/** A server whose module a plugin with an icon serves. */
const SERVED = { name: 'srv', hostname: 'srv.test', ipAddress: null, webmailAddress: null, panelPlugin: { id: 'acme-panel', name: 'Acme Panel', iconVersion: '1.2.0' } }

describe('ServiceHeader panel icon', () => {
  it('shows the icon of the plugin that serves the server, named after the plugin', () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service({ server: SERVED }), ssoLoading: false } })

    const icon = wrapper.get('[data-testid="service-panel-login"] [data-testid="service-panel-plugin-icon"]')
    expect(icon.attributes('src')).toBe('/api/portal/client/plugins/acme-panel/icon?v=1.2.0')
    expect(icon.attributes('alt')).toBe('Acme Panel')
  })

  it('keeps the generic icon when no plugin serves the server', () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service(), ssoLoading: false } })

    expect(wrapper.find('[data-testid="service-panel-plugin-icon"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="service-panel-login"]').find('svg').exists()).toBe(true)
  })
})

describe('ServiceHeader permissions', () => {
  it('offers the control-panel button only to a person allowed single sign-on', async () => {
    const wrapper = mountClient(ServiceHeader, { props: { service: service(), ssoLoading: false } })

    await grantPermissions(Permission.ViewProductsServices)
    expect(wrapper.find('[data-testid="service-panel-login"]').exists()).toBe(false)

    await grantPermissions(Permission.ViewProductsServices | Permission.AllowSingleSignOn)
    expect(wrapper.find('[data-testid="service-panel-login"]').exists()).toBe(true)
  })
})
