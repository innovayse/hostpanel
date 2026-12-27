/**
 * Tests for usePluginActionMenu: a menu knows which of its actions show and whether one runs, and an action outside a
 * menu joins none.
 *
 * @module tests/composables/usePluginActionMenu.test
 */

import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { providePluginActionMenu, usePluginActionMenuItem } from '~/composables/usePluginActionMenu'

describe('usePluginActionMenu', () => {
  it('follows the actions that show and the ones that run', async () => {
    const shown = ref(true)
    const running = ref(false)
    let state: ReturnType<typeof providePluginActionMenu> | undefined
    const Item = defineComponent(() => {
      const inMenu = usePluginActionMenuItem(running)
      return () => h('i', String(inMenu))
    })
    const wrapper = mount(defineComponent(() => {
      state = providePluginActionMenu()
      return () => (shown.value ? h(Item) : null)
    }))
    await nextTick()
    expect(wrapper.text()).toBe('true')
    expect([state!.hasItems.value, state!.running.value]).toEqual([true, false])

    running.value = true
    await nextTick()
    expect(state!.running.value).toBe(true)

    shown.value = false
    await nextTick()
    expect([state!.hasItems.value, state!.running.value]).toEqual([false, false])
    expect(mount(Item).text()).toBe('false')
  })
})
