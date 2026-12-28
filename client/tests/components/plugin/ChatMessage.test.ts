/**
 * Tests for PluginChatMessage: the reader's message as a bubble with its time, the reply as plain text under an avatar
 * and an optional name, the Markdown and caret while it is written, that the assistant thinks before its first words, the status
 * with the time, the copy button once it is finished, and the time only for a message of this session.
 *
 * @module tests/components/plugin/ChatMessage.test
 */

import { describe, expect, it, vi } from 'vitest'
import PluginChatMessage from '~/components/plugin/ChatMessage.vue'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { PLUGIN_COMPONENTS } from '~/tests/helpers/mountPlugin'
import type { PluginChatMessage as Message } from '~/types/pluginchatmessage'
import { PluginChatRole } from '~/types/pluginchatrole'

/**
 * Builds a message.
 *
 * @param over - What differs from an empty reply.
 * @returns The message.
 */
const message = (over: Partial<Message> = {}): Message =>
  ({ key: 1, role: PluginChatRole.Assistant, text: '', links: [], steps: [], results: [], issues: [], status: '', ...over })

/**
 * Mounts a message.
 *
 * @param over - What differs from an empty reply.
 * @param props - Further props.
 * @returns The wrapper.
 */
const mountMessage = (over: Partial<Message> = {}, props: Record<string, unknown> = {}) =>
  mountWithKit(PluginChatMessage, { props: { message: message(over), refresh: [], disabled: false, writing: false, ...props }, components: PLUGIN_COMPONENTS })

describe('PluginChatMessage', () => {
  it('shows the reader\'s message as typed in a bubble, with the time of this session', () => {
    const wrapper = mountMessage({ role: PluginChatRole.User, text: '**Keep** <b>this</b>', sentAt: new Date(2026, 8, 8, 15, 7).getTime() })

    expect(wrapper.get('[data-testid="plugin-chat-user"]').text()).toBe('**Keep** <b>this</b>')
    expect(wrapper.find('strong').exists()).toBe(false)
    expect(wrapper.get('[data-testid="plugin-chat-time"]').text()).toMatch(/3:07/)
    expect(wrapper.get('[data-testid="plugin-chat-time"]').classes()).not.toContain('opacity-0')
  })

  it('shows no time for a message read from the history', () => {
    expect(mountMessage({ role: PluginChatRole.User, text: 'Earlier' }).find('[data-testid="plugin-chat-time"]').exists()).toBe(false)
  })

  it('shows a reply as plain text under the avatar, signed with the name when there is one', () => {
    const wrapper = mountMessage({ text: 'Done **now**' }, { assistantLabel: 'Site assistant' })

    expect(wrapper.find('[data-testid="ui-assistant-mark"]').exists()).toBe(true)
    expect(wrapper.get('[data-testid="plugin-chat-assistant-label"]').text()).toBe('Site assistant')
    expect(wrapper.get('[data-testid="plugin-chat-assistant"] strong').text()).toBe('now')
    expect(wrapper.get('[data-testid="plugin-chat-assistant"]').element.closest('[data-side="other"]')?.className).toContain('max-w-[75ch]')
  })

  it('shows no name line without a name', () => {
    expect(mountMessage({ text: 'Hi' }).find('[data-testid="plugin-chat-assistant-label"]').exists()).toBe(false)
  })

  it('shows that the assistant thinks while a reply has shown nothing, then the text with a caret', async () => {
    const wrapper = mountMessage({}, { writing: true })
    expect(wrapper.get('[data-testid="plugin-chat-status"]').text()).toBe('plugins.chatThinking')

    await wrapper.setProps({ message: message({ text: 'Working', answering: true }) })

    expect(wrapper.get('[data-testid="plugin-chat-status"]').text()).toBe('plugins.chatWriting')
    expect(wrapper.find('[data-testid="plugin-chat-assistant"] span.animate-pulse').exists()).toBe(true)
  })

  it('shows the status with the time only while the reply is written', async () => {
    const wrapper = mountMessage({ status: 'Building pages…' }, { writing: true })

    expect(wrapper.get('[data-testid="plugin-chat-status"]').text()).toBe('Building pages…')
    expect(wrapper.get('[data-testid="plugin-chat-elapsed"]').text()).toBe('0:00')

    await wrapper.setProps({ writing: false })
    expect(wrapper.find('[data-testid="plugin-chat-status"]').exists()).toBe(false)
  })

  it('offers copy once the reply is finished, copying its text', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { clipboard: { writeText } })
    const wrapper = mountMessage({ text: 'The answer' }, { writing: true })
    expect(wrapper.find('[data-testid="plugin-chat-copy"]').exists()).toBe(false)

    await wrapper.setProps({ writing: false })
    await wrapper.get('[data-testid="plugin-chat-copy"]').trigger('click')

    expect(writeText).toHaveBeenCalledWith('The answer')
    vi.unstubAllGlobals()
  })

  it('shows a link of the reply as text', () => {
    const wrapper = mountMessage({ links: [{ key: 2, text: 'Open <b>preview</b>', href: 'https://blog.sites.example.test/', external: true }] })

    const link = wrapper.get('[data-testid="plugin-chat-link"]')
    expect(link.text()).toBe('Open <b>preview</b>')
    expect(link.attributes('rel')).toContain('noopener')
  })

  it('draws an issue of the reply', () => {
    const wrapper = mountMessage({ issues: [{ key: 3, text: 'Theme missing.' }] })

    expect(wrapper.get('[data-testid="plugin-chat-issue"]').text()).toBe('Theme missing.')
  })
})
