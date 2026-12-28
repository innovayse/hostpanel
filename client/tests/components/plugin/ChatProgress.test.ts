/**
 * Tests for PluginChatProgress: a status region with what the assistant does now, and the time since the reply began,
 * which moves every second and is hidden from assistive technology.
 *
 * @module tests/components/plugin/ChatProgress.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import PluginChatProgress from '~/components/plugin/ChatProgress.vue'
import { mountWithKit } from '~/tests/helpers/mountWithKit'

describe('PluginChatProgress', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('says what the assistant does and counts the time since the reply began', async () => {
    const wrapper = mountWithKit(PluginChatProgress, { props: { text: 'Thinking…', since: Date.now() - 58_000 } })
    const elapsed = wrapper.get('[data-testid="plugin-chat-elapsed"]')

    expect(wrapper.attributes('role')).toBe('status')
    expect(wrapper.get('[data-testid="plugin-chat-status"]').text()).toBe('Thinking…')
    expect(elapsed.text()).toBe('0:58')
    expect(elapsed.attributes('aria-hidden')).toBe('true')

    await vi.advanceTimersByTimeAsync(3000)

    expect(elapsed.text()).toBe('1:01')
  })
})
