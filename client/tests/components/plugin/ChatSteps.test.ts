/**
 * Tests for PluginChatSteps: a row per step carrying its state, the stopped note, how many steps are done, and the list
 * folding once every step is done, unless the reader chose otherwise.
 *
 * @module tests/components/plugin/ChatSteps.test
 */

import { describe, expect, it } from 'vitest'
import PluginChatSteps from '~/components/plugin/ChatSteps.vue'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { PluginChatStepState } from '~/types/pluginchatstepstate'

describe('PluginChatSteps', () => {
  it('draws a row per step with its state and counts the finished ones', () => {
    const wrapper = mountWithKit(PluginChatSteps, {
      props: {
        steps: [
          { key: 'a', label: 'Done one', state: PluginChatStepState.Done },
          { key: 'b', label: 'Running one', state: PluginChatStepState.Running },
          { key: 'c', label: 'Stopped one', state: PluginChatStepState.Stopped },
        ],
      },
      mocks: { $t: (key: string, params?: Record<string, unknown>) => (params ? `${key} ${params.done}/${params.total}` : key) },
    })

    expect(wrapper.findAll('[data-testid="plugin-chat-step"]').map(row => row.attributes('data-state'))).toEqual(['done', 'running', 'stopped'])
    expect(wrapper.findAll('[data-testid="plugin-chat-step-stopped"]')).toHaveLength(1)
    expect(wrapper.get('[data-testid="plugin-chat-steps-count"]').text()).toBe('plugins.chatStepsCount 1/3')
  })

  it('folds once every step is done, and opens again when the reader asks', async () => {
    const wrapper = mountWithKit(PluginChatSteps, { props: { steps: [{ key: 'a', label: 'One', state: PluginChatStepState.Running }] } })
    const toggle = wrapper.get('[data-testid="plugin-chat-steps-toggle"]')
    expect(toggle.attributes('aria-expanded')).toBe('true')

    await wrapper.setProps({ steps: [{ key: 'a', label: 'One', state: PluginChatStepState.Done }] })
    expect(toggle.attributes('aria-expanded')).toBe('false')
    expect(wrapper.get('[data-testid="plugin-chat-steps"]').attributes('style')).toContain('display: none')

    await toggle.trigger('click')
    expect(toggle.attributes('aria-expanded')).toBe('true')
  })

  it('stays open when a step failed', () => {
    const wrapper = mountWithKit(PluginChatSteps, {
      props: { steps: [{ key: 'a', label: 'One', state: PluginChatStepState.Done }, { key: 'b', label: 'Two', state: PluginChatStepState.Failed }] },
    })

    expect(wrapper.get('[data-testid="plugin-chat-steps-toggle"]').attributes('aria-expanded')).toBe('true')
  })
})
