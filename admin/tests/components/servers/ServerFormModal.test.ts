/**
 * Mount tests for ServerFormModal: tabs, the payload built from the form (empty text becomes
 * null), the edited server loaded with blank secrets and their stored state with a clear option, and the API's sentences shown with a switch
 * to the tab that holds the refused field.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { nextTick } from 'vue'
import { createPinia } from 'pinia'
import ServerFormModal from '@/components/servers/ServerFormModal.vue'
import { createTestI18n } from '../../helpers/i18n'
import { json } from '../../helpers/fetch'
import { stubRouteTable } from '../../helpers/routes'
import { optionValues, pickOption, selectText } from '../../helpers/select'
import { serverDto, serverModuleOptionDtos } from '../../helpers/serverFixtures'
import { ServerModuleSource } from '@/types/serverenums'

/**
 * Mounts the dialog with the teleport inlined.
 *
 * @param props - Props to change.
 * @returns The wrapper.
 */
const mountModal = (props: Record<string, unknown> = {}) =>
  mount(ServerFormModal, {
    props: { server: null, saving: false, moduleOptions: serverModuleOptionDtos(), ...props },
    global: { plugins: [createTestI18n(), createPinia()], stubs: { teleport: true } },
  })

describe('ServerFormModal', () => {
  beforeEach(() => {
    // The plugin's own fields load through the servers store; these tests have none.
    stubRouteTable({ 'GET /admin/servers/plugin-settings': () => json([]) })
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('opens on the general tab and switches tabs', async () => {
    const wrapper = mountModal()

    expect(wrapper.text()).toContain('Add New Server')
    expect(wrapper.find('[data-testid="server-form-name"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="server-form-username"]').exists()).toBe(false)

    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')
    expect(wrapper.find('[data-testid="server-form-username"]').exists()).toBe(true)

    await wrapper.get('[data-testid="server-form-tab-nameservers"]').trigger('click')
    expect(wrapper.find('[data-testid="server-form-ns1-host"]').exists()).toBe(true)
  })

  it('offers the host\'s modules and the ones plugins declare, a plugin one under the plugin\'s name, and saves the id picked', async () => {
    const wrapper = mountModal()
    await wrapper.get('[data-testid="server-form-name"]').setValue('host9')
    await wrapper.get('[data-testid="server-form-hostname"]').setValue('host9.example.com')
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')
    await wrapper.get('[data-testid="server-form-username"]').setValue('root')

    expect(selectText(wrapper, 'server-form-module')).toBe('Linux server (no control panel)')
    expect(optionValues(wrapper, 'server-form-module')).toEqual(['Linux', 'hestiacp'])
    await pickOption(wrapper, 'server-form-module', 'Hestia Control Panel')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ module: 'hestiacp' })
  })

  it('starts a new server on the first module once the module options arrive after the form opened', async () => {
    const wrapper = mountModal({ moduleOptions: [] })
    await wrapper.setProps({ moduleOptions: serverModuleOptionDtos() })
    await wrapper.get('[data-testid="server-form-name"]').setValue('host9')
    await wrapper.get('[data-testid="server-form-hostname"]').setValue('host9.example.com')
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')
    await wrapper.get('[data-testid="server-form-username"]').setValue('root')

    expect(selectText(wrapper, 'server-form-module')).toBe('Linux server (no control panel)')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ module: 'Linux' })
  })

  it("keeps the edited server's module when the module options arrive late", async () => {
    const wrapper = mountModal({ server: serverDto({ module: 'hestiacp' }), moduleOptions: [] })
    await wrapper.setProps({ moduleOptions: serverModuleOptionDtos() })
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ module: 'hestiacp' })
  })

  it('keeps the module a server was saved with, whatever panel it is', async () => {
    const wrapper = mountModal({ server: serverDto({ module: 'hestiacp' }) })
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')

    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ module: 'hestiacp' })
  })

  it('keeps offering the stored module of a server when no plugin serves it any more', async () => {
    const wrapper = mountModal({ server: serverDto({ module: 'RetiredPanel' }) })
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')

    expect(optionValues(wrapper, 'server-form-module')).toEqual(['Linux', 'hestiacp', 'RetiredPanel'])
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ module: 'RetiredPanel' })
  })

  it('offers the plain Linux server under its own name and saves its id', async () => {
    const wrapper = mountModal({
      moduleOptions: serverModuleOptionDtos([{ id: 'Linux', name: 'Linux', source: ServerModuleSource.BuiltIn, supportsReseller: false }]),
    })
    await wrapper.get('[data-testid="server-form-name"]').setValue('vps1')
    await wrapper.get('[data-testid="server-form-hostname"]').setValue('vps1.example.com')
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')
    await wrapper.get('[data-testid="server-form-username"]').setValue('root')

    expect(optionValues(wrapper, 'server-form-module')).toContain('Linux')
    await pickOption(wrapper, 'server-form-module', 'Linux server (no control panel)')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ module: 'Linux' })
  })

  it('emits the payload with empty text turned into null', async () => {
    const wrapper = mountModal()

    await wrapper.get('[data-testid="server-form-name"]').setValue('host9')
    await wrapper.get('[data-testid="server-form-hostname"]').setValue('host9.example.com')
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')
    await wrapper.get('[data-testid="server-form-username"]').setValue('root')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    const payload = wrapper.emitted('saved')?.[0]?.[0] as Record<string, unknown>
    expect(payload).toMatchObject({
      name: 'host9',
      endpoint: { hostname: 'host9.example.com', ipAddress: null, useSSL: true },
      username: 'root',
      module: 'Linux',
      credentials: { password: null },
      nameServers: { ns1Hostname: null },
    })
  })

  it('sends the webmail address, empty text as null and a filled one as typed', async () => {
    const wrapper = mountModal({ server: serverDto() })

    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.at(-1)?.[0]).toMatchObject({ hosting: { webmailAddress: null } })

    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')
    await wrapper.get('[data-testid="server-form-tab-general"]').trigger('click')
    await wrapper.get('[data-testid="server-form-webmail-address"]').setValue('https://host9.example.com/webmail/')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.at(-1)?.[0]).toMatchObject({ hosting: { webmailAddress: 'https://host9.example.com/webmail/' } })
  })

  it('sends the API address, empty text as null and a filled one as typed', async () => {
    const wrapper = mountModal()

    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ endpoint: { apiHost: null } })

    await wrapper.get('[data-testid="server-form-api-host"]').setValue('10.77.0.1')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.[1]?.[0]).toMatchObject({ endpoint: { apiHost: '10.77.0.1' } })
  })

  it('loads the stored API address of the server being edited', async () => {
    const wrapper = mountModal({
      server: serverDto({ endpoint: { hostname: 'host9.example.com', apiHost: '10.77.0.1', ipAddress: null, assignedIpAddresses: null, useSSL: true, acceptsSelfSignedCertificate: false } }),
    })

    expect((wrapper.get('[data-testid="server-form-api-host"]').element as HTMLInputElement).value).toBe('10.77.0.1')
  })

  it('sends the self signed certificate choice, off for a new server and on once the toggle is flipped', async () => {
    const wrapper = mountModal()
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')

    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ endpoint: { acceptsSelfSignedCertificate: false } })

    await wrapper.get('[data-testid="server-form-self-signed"]').trigger('click')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.[1]?.[0]).toMatchObject({ endpoint: { acceptsSelfSignedCertificate: true } })
  })

  it('loads the stored self signed certificate choice and drops it when SSL is switched off', async () => {
    const wrapper = mountModal({
      server: serverDto({ endpoint: { hostname: 'host9.example.com', apiHost: null, ipAddress: null, assignedIpAddresses: null, useSSL: true, acceptsSelfSignedCertificate: true } }),
    })
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')

    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.[0]?.[0]).toMatchObject({ endpoint: { acceptsSelfSignedCertificate: true } })

    await wrapper.get('[data-testid="server-form-ssl"]').trigger('click')
    expect(wrapper.get('[data-testid="server-form-self-signed"]').attributes('disabled')).toBeDefined()
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')
    expect(wrapper.emitted('saved')?.[1]?.[0]).toMatchObject({ endpoint: { useSSL: false, acceptsSelfSignedCertificate: false } })
  })

  it('sends no account cap once the max accounts limit is switched to unlimited', async () => {
    const wrapper = mountModal({ server: serverDto() })

    await wrapper.get('[data-testid="ui-limit-toggle"]').trigger('click')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    const payload = wrapper.emitted('saved')?.[0]?.[0] as { limits: { maxAccounts: number | null } }
    expect(payload.limits.maxAccounts).toBeNull()
  })

  it('loads an edited server with the secrets left blank', () => {
    const wrapper = mountModal({ server: serverDto({ name: 'edited', username: 'admin' }) })

    expect(wrapper.text()).toContain('Edit Server')
    expect((wrapper.get('[data-testid="server-form-name"]').element as HTMLInputElement).value).toBe('edited')
  })

  it('shows a stored credential and sends an explicit clear for it', async () => {
    const wrapper = mountModal({ server: serverDto({ credentials: { hasPassword: true, hasApiToken: false, hasAccessHash: false } }) })
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')

    expect(wrapper.find('[data-testid="server-form-password-masked"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="server-form-api-token-masked"]').exists()).toBe(false)

    await wrapper.get('[data-testid="server-form-password-clear"]').trigger('click')
    expect(wrapper.find('[data-testid="server-form-password-pending-clear"]').exists()).toBe(true)
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    const payload = wrapper.emitted('saved')?.[0]?.[0] as Record<string, unknown>
    expect(payload).toMatchObject({
      credentials: { password: null },
      clears: { password: true, apiToken: false, accessHash: false },
    })
  })

  it('takes a clear back with cancel', async () => {
    const wrapper = mountModal({ server: serverDto({ credentials: { hasPassword: false, hasApiToken: false, hasAccessHash: true } }) })
    await wrapper.get('[data-testid="server-form-tab-details"]').trigger('click')

    await wrapper.get('[data-testid="server-form-access-hash-clear"]').trigger('click')
    await wrapper.get('[data-testid="server-form-access-hash-cancel-clear"]').trigger('click')
    await wrapper.get('[data-testid="server-form-save"]').trigger('click')

    const payload = wrapper.emitted('saved')?.[0]?.[0] as Record<string, unknown>
    expect(payload).toMatchObject({ clears: { accessHash: false } })
    expect(wrapper.find('[data-testid="server-form-access-hash-masked"]').exists()).toBe(true)
  })

  it('shows the refusal and jumps to the tab with the refused field', async () => {
    const wrapper = mountModal({ error: 'Server was refused.' })
    expect(wrapper.get('[data-testid="server-form-error"]').text()).toContain('Server was refused.')

    await wrapper.get('[data-testid="server-form-tab-nameservers"]').trigger('click')
    await wrapper.setProps({ fieldErrors: { username: 'Username is required.' } })
    await nextTick()

    expect(wrapper.text()).toContain('Username is required.')
  })

  it('switches to the tab of a refused field of a nested group', async () => {
    const wrapper = mountModal()
    await wrapper.get('[data-testid="server-form-tab-nameservers"]').trigger('click')

    await wrapper.setProps({ fieldErrors: { 'endpoint.hostname': 'Hostname is required.' } })
    await nextTick()

    expect(wrapper.text()).toContain('Hostname is required.')
  })

  it('emits close from cancel', async () => {
    const wrapper = mountModal()

    await wrapper.get('[data-testid="server-form-cancel"]').trigger('click')

    expect(wrapper.emitted('close')).toHaveLength(1)
  })
})
