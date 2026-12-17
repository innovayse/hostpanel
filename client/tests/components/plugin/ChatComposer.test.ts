/**
 * Tests for PluginChatComposer: the field is the chat's v-model, Enter and the Send button ask to send (Send disabled
 * when nothing can be sent), Send becomes Stop while a reply streams, and the hint and length cap are there.
 *
 * @module tests/components/plugin/ChatComposer.test
 */

import { describe, expect, it } from 'vitest'
import { defineComponent, h, nextTick, ref, type Component } from 'vue'
import type { VueWrapper } from '@vue/test-utils'
import PluginChatComposer from '~/components/plugin/ChatComposer.vue'
import { providePluginView } from '~/composables/usePluginView'
import { mountWithKit } from '~/tests/helpers/mountWithKit'

/** The composer under test and a way to change its props, as a plugin view renders it. */
interface MountedComposer {
  /** The composer itself. */
  wrapper: VueWrapper
  /** Changes props and waits for the render. */
  setProps: (next: Record<string, unknown>) => Promise<void>
}

/**
 * Mounts the composer inside a plugin view, which its microphone reads.
 *
 * @param props - Props over the defaults.
 * @returns The composer and a way to change its props.
 */
const mountComposer = (props: Record<string, unknown> = {}): MountedComposer => {
  const current = ref<Record<string, unknown>>({ modelValue: 'Hello', placeholder: 'Say it', streaming: false, canSend: true, ...props })
  const Host = defineComponent({
    setup() {
      providePluginView({
        pluginId: 'acme-sites',
        values: {},
        externalOrigins: [],
        frameOrigins: [],
        refreshes: ref({}),
        refresh: () => undefined,
        open: () => undefined,
        adopt: () => () => undefined,
        track: () => undefined,
      })
      return () => h(PluginChatComposer as Component, current.value)
    },
  })
  const host = mountWithKit(Host)
  return {
    wrapper: host.findComponent(PluginChatComposer) as VueWrapper,
    setProps: async (next) => {
      current.value = { ...current.value, ...next }
      await nextTick()
    },
  }
}

describe('PluginChatComposer', () => {
  it('shows the placeholder, the hint and the text', () => {
    const { wrapper } = mountComposer()

    expect(wrapper.get('[data-testid="plugin-chat-input"]').attributes('placeholder')).toBe('Say it')
    expect((wrapper.get('[data-testid="plugin-chat-input"]').element as HTMLTextAreaElement).value).toBe('Hello')
    expect(wrapper.get('[data-testid="plugin-chat-hint"]').text()).toBe('plugins.chatHint')
  })

  it('passes typing on as the model', async () => {
    const { wrapper } = mountComposer()

    await wrapper.get('[data-testid="plugin-chat-input"]').setValue('Hi there')

    expect(wrapper.emitted('update:modelValue')).toEqual([['Hi there']])
  })

  it('asks to send from the button and from Enter, and has the button off when nothing can be sent', async () => {
    const { wrapper, setProps } = mountComposer()
    await wrapper.get('[data-testid="plugin-chat-send"]').trigger('click')
    await wrapper.get('[data-testid="plugin-chat-input"]').trigger('keydown', { key: 'Enter' })
    expect(wrapper.emitted('send')).toHaveLength(2)

    await setProps({ canSend: false })
    expect(wrapper.get('[data-testid="plugin-chat-send"]').attributes('disabled')).toBeDefined()
  })

  it('turns Send into a labelled Stop while a reply streams', async () => {
    const { wrapper } = mountComposer({ streaming: true })

    expect(wrapper.find('[data-testid="plugin-chat-send"]').exists()).toBe(false)
    const stop = wrapper.get('[data-testid="plugin-chat-stop"]')
    expect(stop.attributes('aria-label')).toBe('plugins.chatStop')

    await stop.trigger('click')
    expect(wrapper.emitted('stop')).toHaveLength(1)
  })

  it('keeps Send and Stop as one button element, so the focus is not lost when a reply starts', async () => {
    const { wrapper, setProps } = mountComposer()
    const button = wrapper.get('[data-testid="plugin-chat-send"]').element

    await setProps({ streaming: true })

    expect(wrapper.get('[data-testid="plugin-chat-stop"]').element).toBe(button)
    expect(wrapper.find('[data-testid="plugin-chat-send"]').exists()).toBe(false)
    expect(button.getAttribute('disabled')).toBeNull()
  })

  it('caps the field at the length it is given', () => {
    const { wrapper } = mountComposer({ maxLength: 80 })

    expect(wrapper.get('[data-testid="plugin-chat-input"]').attributes('maxlength')).toBe('80')
  })
})
