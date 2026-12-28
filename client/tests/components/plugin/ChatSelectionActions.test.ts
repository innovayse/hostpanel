/**
 * Tests for PluginChatSelectionActions: a button writes the beginning of the message and never sends it.
 *
 * @module tests/components/plugin/ChatSelectionActions.test
 */

import { describe, expect, it } from 'vitest'
import PluginChatSelectionActions from '~/components/plugin/ChatSelectionActions.vue'
import { mountClient } from '~/tests/helpers/mountClient'

/** Two actions, the second without a text of its own. */
const ACTIONS = [{ label: 'Text', text: 'Change the text to:' }, { label: 'Remove this' }]

describe('PluginChatSelectionActions', () => {
  it('writes the beginning of the message and asks for the focus', async () => {
    const wrapper = mountClient(PluginChatSelectionActions, { props: { actions: ACTIONS, disabled: false, modelValue: '' } })

    await wrapper.get('[data-testid="plugin-chat-selection-action-0"]').trigger('click')

    expect(wrapper.emitted('update:modelValue')).toEqual([['Change the text to: ']])
    expect(wrapper.emitted('chosen')).toHaveLength(1)
  })

  it('replaces another action\'s beginning and keeps what the reader wrote', async () => {
    const wrapper = mountClient(PluginChatSelectionActions, { props: { actions: ACTIONS, disabled: false, modelValue: 'Change the text to: Hello' } })

    await wrapper.get('[data-testid="plugin-chat-selection-action-1"]').trigger('click')

    expect(wrapper.emitted('update:modelValue')).toEqual([['Remove this Hello']])
  })

  it('does nothing while a reply streams', async () => {
    const wrapper = mountClient(PluginChatSelectionActions, { props: { actions: ACTIONS, disabled: true, modelValue: '' } })

    await wrapper.get('[data-testid="plugin-chat-selection-action-0"]').trigger('click')

    expect(wrapper.emitted('update:modelValue')).toBeUndefined()
  })
})
