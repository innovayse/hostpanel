/**
 * Tests for `useSmoothText`: a burst is written out over several frames and ends as the whole text, a small piece and a
 * text that is not being received are drawn at once, and so is everything for a reader who asks for reduced motion.
 *
 * @module tests/composables/useSmoothText.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { mount } from '@vue/test-utils'
import { useSmoothText } from '~/composables/useSmoothText'

/** A burst longer than what is drawn at once. */
const BURST = 'The home page opens with a banner. '.repeat(20)

/**
 * Mounts a text around the composable.
 *
 * @param text - The text at the start.
 * @param growing - Whether it is still being received.
 * @returns The source and the wrapper that draws the part shown.
 */
const mountText = (text = '', growing = true) => {
  const source = ref(text)
  const wrapper = mount(defineComponent({
    setup() {
      const shown = useSmoothText(() => source.value, () => growing)
      return () => h('pre', shown.value)
    },
  }))
  return { source, wrapper }
}

describe('useSmoothText', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['requestAnimationFrame', 'cancelAnimationFrame', 'performance'] })
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  it('writes a burst out over several frames, up to the whole text', async () => {
    const { source, wrapper } = mountText()

    source.value = BURST
    await nextTick()
    const first = wrapper.element.textContent ?? ''
    expect(first.length).toBeGreaterThan(0)
    expect(first.length).toBeLessThan(BURST.length)
    expect(BURST.startsWith(first)).toBe(true)

    vi.advanceTimersByTime(3000)
    await nextTick()
    expect(wrapper.element.textContent).toBe(BURST)
  })

  it('draws a small piece at once', async () => {
    const { source, wrapper } = mountText('One ')

    source.value = 'One two'
    await nextTick()
    await nextTick()

    expect(wrapper.element.textContent).toBe('One two')
  })

  it('draws a text that is not being received as it is', async () => {
    const { source, wrapper } = mountText(BURST, false)
    expect(wrapper.element.textContent).toBe(BURST)

    source.value = BURST + BURST
    await nextTick()
    await nextTick()

    expect(wrapper.element.textContent).toBe(BURST + BURST)
  })

  it('draws everything at once for a reader who asks for reduced motion', async () => {
    vi.stubGlobal('matchMedia', () => ({ matches: true }))
    const { source, wrapper } = mountText()

    source.value = BURST
    await nextTick()
    await nextTick()

    expect(wrapper.element.textContent).toBe(BURST)
  })
})
