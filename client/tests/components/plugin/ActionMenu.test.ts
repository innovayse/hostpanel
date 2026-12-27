/**
 * Tests for PluginActionMenu: the secondary actions of a compact header behind one button. The rows stay
 * mounted while the menu is closed. The panel really goes to `<body>` here: the stand-in for `Teleport` mounts its
 * content anew at every render, which rows that report themselves to the menu would answer with another render.
 *
 * @module tests/components/plugin/ActionMenu.test
 */

import { DOMWrapper } from '@vue/test-utils'
import type { VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { StubServer } from '~/tests/helpers/stubServer'
import { mountBlocks, ROUTES_URL, startPluginApi, TEST_ROUTES } from '~/tests/helpers/mountPlugin'
import { settle } from '~/tests/helpers/settle'
import type { PluginActionBlock } from '~/types/pluginblock'
import { PluginBlockKind } from '~/types/pluginblockkind'
import { PluginBlockTone } from '~/types/pluginblocktone'

/** The stub API of the running test, closed after it. */
let api: StubServer | undefined

/** The view of the running test, unmounted after it so its panel leaves `<body>`. */
let wrapper: VueWrapper | undefined

afterEach(async () => {
  wrapper?.unmount()
  wrapper = undefined
  await api?.close()
  api = undefined
  vi.unstubAllGlobals()
})

/**
 * An action that shows while its flag of the site holds.
 *
 * @param label - The action's label.
 * @param flag - The field of the site its condition reads.
 * @returns The block.
 */
const action = (label: string, flag: string): PluginActionBlock => ({
  kind: PluginBlockKind.Action,
  label,
  route: TEST_ROUTES.publish,
  visibleWhen: { route: TEST_ROUTES.site, field: flag, equals: true },
})

/**
 * Mounts a compact header with a primary action and two secondary ones.
 *
 * @param site - What the site route answers.
 * @returns The mounted view.
 */
const mountHeader = async (site: Record<string, unknown>): Promise<VueWrapper> => {
  api = await startPluginApi({
    [`GET ${ROUTES_URL}/sites/7`]: { body: site },
    [`POST ${ROUTES_URL}/sites/7/publish`]: { body: { message: 'Done.' } },
  })
  const view = mountBlocks([{
    kind: PluginBlockKind.Header,
    compact: true,
    title: 'Site',
    actions: [
      { ...action('Publish', 'publish'), style: PluginBlockTone.Primary },
      action('Preview', 'preview'),
      action('Redeploy', 'redeploy'),
    ],
  }], { options: { stubs: { teleport: false } } })
  wrapper = view
  await settle()
  return view
}

/**
 * The rows of the menu.
 *
 * @returns The rows, in menu order.
 */
const rows = (): DOMWrapper<Element>[] => new DOMWrapper(document.body).findAll('[data-testid="plugin-action-menu-items"] [role="menuitem"]')

describe('PluginActionMenu', () => {
  it('keeps the primary action in the bar and lists the others that show', async () => {
    const view = await mountHeader({ publish: true, preview: true, redeploy: false })

    expect(view.findAll('[data-testid="plugin-action-button"]:not([role="menuitem"])').map(button => button.text())).toEqual(['Publish'])
    expect(rows().map(row => row.text())).toEqual(['Preview'])
    expect(view.get('[data-testid="plugin-action-menu-trigger"]').attributes('aria-expanded')).toBe('false')
  })

  it('hides its button while no action shows', async () => {
    const view = await mountHeader({ publish: true, preview: false, redeploy: false })

    expect(view.get('[data-testid="plugin-action-menu"]').attributes('style')).toContain('display: none')
  })

  it('closes on a choice, runs it and shows its sentence under the header', async () => {
    const view = await mountHeader({ publish: true, preview: true, redeploy: true })
    const trigger = view.get('[data-testid="plugin-action-menu-trigger"]')
    await trigger.trigger('click')
    expect(trigger.attributes('aria-expanded')).toBe('true')

    await rows()[1]!.trigger('click')
    await settle()

    expect(trigger.attributes('aria-expanded')).toBe('false')
    expect(trigger.attributes('aria-busy')).toBe('false')
    expect(view.get('[data-testid="plugin-header-message"]').text()).toBe('Done.')
  })
})
