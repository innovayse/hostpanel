/**
 * Unit tests for UiSheetPanel: anchored in place from `sm` up, a bottom sheet with a veil on a phone.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import UiSheetPanel from '~/components/ui/UiSheetPanel.vue'

/**
 * Makes matchMedia answer every query with one result.
 *
 * @param matches Whether the phone query matches.
 */
const stubPhone = (matches: boolean): void => {
  vi.stubGlobal('matchMedia', (query: string) => ({ matches, media: query, addEventListener: vi.fn(), removeEventListener: vi.fn() }))
}

describe('UiSheetPanel', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('stays in place with the anchored classes from sm up', () => {
    stubPhone(false)
    const wrapper = mountWithKit(UiSheetPanel, { props: { open: true, anchoredClass: 'absolute mt-2' }, slots: { default: 'Items' } })

    const panel = wrapper.find('[data-ui-sheet]')
    expect(panel.classes()).toContain('absolute')
    expect(panel.text()).toBe('Items')
    expect(wrapper.find('[data-testid="ui-sheet-backdrop"]').exists()).toBe(false)
  })

  it('opens as a bottom sheet with a veil that emits close on a phone', async () => {
    stubPhone(true)
    const wrapper = mountWithKit(UiSheetPanel, { props: { open: true, anchoredClass: 'absolute mt-2' } })
    await flushPromises()

    const panel = wrapper.find('[data-ui-sheet]')
    expect(panel.classes()).toContain('bottom-0')
    await wrapper.find('[data-testid="ui-sheet-backdrop"]').trigger('click')

    expect(wrapper.emitted('close')).toHaveLength(1)
  })
})
