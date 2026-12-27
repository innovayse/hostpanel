/**
 * Tests for PluginChatIdeas: the ready-made messages open from one button, and a choice sends its text.
 *
 * @module tests/components/plugin/ChatIdeas.test
 */

import { describe, expect, it } from 'vitest'
import PluginChatIdeas from '~/components/plugin/ChatIdeas.vue'
import { mountClient } from '~/tests/helpers/mountClient'

describe('PluginChatIdeas', () => {
  it('lists the messages once opened and picks the text of the chosen one', async () => {
    const wrapper = mountClient(PluginChatIdeas, {
      props: { suggestions: [{ label: 'Gallery', text: 'Add a photo gallery' }, { label: 'Opening hours' }], disabled: false },
    })
    expect(wrapper.find('[data-testid="plugin-chat-quick-0"]').exists()).toBe(false)

    for (const position of [0, 1]) {
      await wrapper.get('[data-testid="plugin-chat-ideas"]').trigger('click')
      await wrapper.get(`[data-testid="plugin-chat-quick-${position}"]`).trigger('click')
    }

    expect(wrapper.emitted('pick')).toEqual([['Add a photo gallery'], ['Opening hours']])
    expect(wrapper.get('[data-testid="plugin-chat-ideas"]').attributes('aria-expanded')).toBe('false')
  })
})
