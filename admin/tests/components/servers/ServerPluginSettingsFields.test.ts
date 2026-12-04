/**
 * Mount tests for ServerPluginSettingsFields: the fields of the module's plugin rendered from its schema, plain values loaded
 * as saved, a stored secret never shown and kept when left blank, an emptied plain value sent as a clear, and nothing shown
 * for a module without fields.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import ServerPluginSettingsFields from '@/components/servers/ServerPluginSettingsFields.vue'
import { createTestI18n } from '../../helpers/i18n'
import { json } from '../../helpers/fetch'
import { stubRouteTable } from '../../helpers/routes'

/** The fields a plugin declares: a port saved as 2087 and an API key that is set. */
const fields = [
  {
    field: { key: 'apiPort', label: 'API port', description: null, placeholder: '2087', kind: 'Number', required: false, min: 1, max: 65535, options: [] },
    value: '2087',
    hasValue: true,
  },
  {
    field: { key: 'apiKey', label: 'API key', description: null, placeholder: null, kind: 'Secret', required: false, min: null, max: null, options: [] },
    value: null,
    hasValue: true,
  },
]

/**
 * Mounts the fields bound to plain refs the test reads back.
 *
 * @param module - The module chosen.
 * @returns The wrapper and the bound state.
 */
const mountFields = async (module = 'demo-panel') => {
  const state = { values: {} as Record<string, string>, clears: [] as string[] }
  const wrapper = mount(ServerPluginSettingsFields, {
    props: {
      module,
      serverId: 7,
      fieldErrors: {},
      values: state.values,
      clears: state.clears,
      'onUpdate:values': (value: Record<string, string>) => { state.values = value },
      'onUpdate:clears': (value: string[]) => { state.clears = value },
    },
    global: { plugins: [createTestI18n()] },
  })
  await flushPromises()
  return { wrapper, state }
}

describe('ServerPluginSettingsFields', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('renders the declared fields, a plain value as saved and a secret left blank', async () => {
    const fetch = stubRouteTable({ 'GET /admin/servers/plugin-settings': () => json(fields) })

    const { wrapper, state } = await mountFields()

    expect(String(fetch.mock.calls[0]?.[0])).toContain('module=demo-panel')
    expect(String(fetch.mock.calls[0]?.[0])).toContain('serverId=7')
    expect(wrapper.find('[data-testid="server-plugin-setting-apiPort"]').exists()).toBe(true)
    expect(state.values).toEqual({ apiPort: '2087', apiKey: '' })
  })

  it('sends an emptied plain value as a clear and keeps it otherwise', async () => {
    stubRouteTable({ 'GET /admin/servers/plugin-settings': () => json(fields) })
    const { wrapper, state } = await mountFields()

    await wrapper.get('[data-testid="server-plugin-setting-apiPort"]').setValue('')

    expect(state.clears).toEqual(['apiPort'])
    await wrapper.setProps({ values: state.values, clears: state.clears })
    await wrapper.get('[data-testid="server-plugin-setting-apiPort"]').setValue('2088')
    expect(state.clears).toEqual([])
    expect(state.values.apiPort).toBe('2088')
  })

  it('shows nothing for a module whose plugin declares no fields', async () => {
    stubRouteTable({ 'GET /admin/servers/plugin-settings': () => json([]) })

    const { wrapper } = await mountFields('Linux')

    expect(wrapper.find('[data-testid="server-plugin-settings"]').exists()).toBe(false)
  })

  it('says so when the fields cannot be read', async () => {
    stubRouteTable({})

    const { wrapper } = await mountFields()

    expect(wrapper.find('[data-testid="server-plugin-settings-error"]').exists()).toBe(true)
  })
})
