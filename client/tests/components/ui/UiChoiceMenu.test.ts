/**
 * Unit tests for UiChoiceMenu: the trigger names what is chosen, the menu checks it, and only another choice is emitted.
 */
import { describe, expect, it } from 'vitest'
import type { VueWrapper } from '@vue/test-utils'
import { Monitor, Smartphone } from 'lucide-vue-next'
import UiChoiceMenu from '~/components/ui/UiChoiceMenu.vue'
import { mountClient } from '~/tests/helpers/mountClient'

/**
 * Opens the menu and presses one option.
 *
 * @param wrapper - The mounted menu.
 * @param testid - The option's test id.
 * @returns The option's `aria-checked` before the press.
 */
const press = async (wrapper: VueWrapper, testid: string): Promise<string | undefined> => {
  await wrapper.get('[data-testid="size"]').trigger('click')
  const option = wrapper.get(`[data-testid="${testid}"]`)
  const checked = option.attributes('aria-checked')
  await option.trigger('click')
  return checked
}

describe('UiChoiceMenu', () => {
  it('names the chosen option, checks it, and emits another one only', async () => {
    const wrapper = mountClient(UiChoiceMenu, {
      props: {
        label: 'Screen size',
        testid: 'size',
        modelValue: 'desktop',
        options: [
          { value: 'desktop', label: 'Desktop', icon: Monitor, testid: 'size-desktop' },
          { value: 'phone', label: 'Phone', icon: Smartphone, testid: 'size-phone' },
        ],
      },
    })
    expect(wrapper.get('[data-testid="size"]').attributes('aria-label')).toBe('Screen size: Desktop')

    expect(await press(wrapper, 'size-desktop')).toBe('true')
    expect(wrapper.emitted('update:modelValue')).toBeUndefined()
    expect(await press(wrapper, 'size-phone')).toBe('false')
    expect(wrapper.emitted('update:modelValue')).toEqual([['phone']])
  })

  it('writes the chosen name on the trigger when asked to, without icons', () => {
    const wrapper = mountClient(UiChoiceMenu, {
      props: { label: 'Part', testid: 'part', showLabel: true, modelValue: 'site', options: [{ value: 'site', label: 'Site' }, { value: 'admin', label: 'Admin' }] },
    })

    expect(wrapper.get('[data-testid="part"]').text()).toBe('Site')
  })
})
