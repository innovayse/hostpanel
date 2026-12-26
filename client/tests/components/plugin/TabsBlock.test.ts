/**
 * Tests for PluginTabsBlock: only the open tab's blocks are rendered, so a closed tab reads no route.
 *
 * @module tests/components/plugin/TabsBlock.test
 */

import { afterEach, describe, expect, it, vi } from 'vitest'
import type { StubServer } from '~/tests/helpers/stubServer'
import { mountBlocks, ROUTES_URL, startPluginApi, TEST_ROUTES } from '~/tests/helpers/mountPlugin'
import { PluginBlockKind } from '~/types/pluginblockkind'
import { settle } from '~/tests/helpers/settle'

/** The stub API of the running test, closed after it. */
let api: StubServer | undefined

afterEach(async () => {
  await api?.close()
  api = undefined
  // Cleared before the globals are unstubbed, which takes the setup's `navigateTo` stand-in away with them.
  vi.mocked(navigateTo).mockClear()
  vi.unstubAllGlobals()
})

describe('PluginTabsBlock', () => {
  it('renders the first tab, reads a closed tab only when opened', async () => {
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { status: 'Live' } } })
    const wrapper = mountBlocks([{
      kind: PluginBlockKind.Tabs,
      tabs: [
        { id: 'overview', title: '<b>Overview</b>', blocks: [{ kind: PluginBlockKind.Text, text: 'First' }] },
        { id: 'status', title: 'Status', blocks: [{ kind: PluginBlockKind.Badge, source: { route: TEST_ROUTES.site, field: 'status' } }] },
      ],
    }])
    await settle()

    expect(wrapper.get('[data-testid="plugin-text"]').text()).toBe('First')
    expect(wrapper.get('[data-testid="ui-tab-overview"]').text()).toBe('<b>Overview</b>')
    expect(api.requests).toHaveLength(0)

    await wrapper.get('[data-testid="ui-tab-status"]').trigger('click')
    await settle()

    expect(wrapper.find('[data-testid="plugin-text"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="plugin-badge"]').text()).toBe('Live')
    expect(api.requests).toHaveLength(1)
  })

  it('draws its actions on the tab row, whichever tab is open', () => {
    const wrapper = mountBlocks([{
      kind: PluginBlockKind.Tabs,
      actions: [{ kind: PluginBlockKind.Action, label: 'New', route: TEST_ROUTES.publish }],
      tabs: [{ id: 'one', title: 'One', blocks: [] }],
    }])

    expect(wrapper.get('[data-testid="plugin-action-button"]').text()).toBe('New')
  })

  it('moves its actions below the tabs instead of hiding a tab when the row is narrow', () => {
    const wrapper = mountBlocks([{
      kind: PluginBlockKind.Tabs,
      actions: [{ kind: PluginBlockKind.Action, label: 'New', route: TEST_ROUTES.publish }],
      tabs: [{ id: 'one', title: 'One', blocks: [] }],
    }])

    const row = wrapper.get('[data-testid="plugin-tabs-row"]')
    expect(row.classes()).toContain('flex-wrap')
    expect(row.element.firstElementChild?.classList.contains('basis-[max-content]')).toBe(true)
  })

  it('keeps several actions together at the end of the row', () => {
    const wrapper = mountBlocks([{
      kind: PluginBlockKind.Tabs,
      actions: [
        { kind: PluginBlockKind.Action, label: 'New', route: TEST_ROUTES.publish },
        { kind: PluginBlockKind.Action, label: 'Reset', route: TEST_ROUTES.publish },
      ],
      tabs: [{ id: 'one', title: 'One', blocks: [] }],
    }])

    const actions = wrapper.get('[data-testid="plugin-tabs-actions"]')
    expect(actions.classes()).toContain('ml-auto')
    expect(actions.findAll('[data-testid="plugin-action-button"]').map(button => button.text())).toEqual(['New', 'Reset'])
  })
})
