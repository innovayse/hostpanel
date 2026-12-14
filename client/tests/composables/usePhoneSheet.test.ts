/**
 * Unit tests for usePhoneSheet: the flag follows Tailwind's `sm` breakpoint query once mounted.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { flushPromises, mount } from '@vue/test-utils'
import { PHONE_SHEET_QUERY, usePhoneSheet } from '~/composables/usePhoneSheet'

/**
 * Makes matchMedia answer every query with one result.
 *
 * @param matches Whether the query matches.
 * @returns The queries asked.
 */
const stubMatchMedia = (matches: boolean): string[] => {
  const asked: string[] = []
  vi.stubGlobal('matchMedia', (query: string) => {
    asked.push(query)
    return { matches, media: query, addEventListener: vi.fn(), removeEventListener: vi.fn() }
  })
  return asked
}

/**
 * Mounts a component that renders the flag.
 *
 * @returns The rendered flag text once the media query has been read.
 */
const renderFlag = async (): Promise<string> => {
  const wrapper = mount(defineComponent({
    setup() {
      const phone = usePhoneSheet()
      return () => h('span', String(phone.value))
    },
  }))
  await flushPromises()
  return wrapper.text()
}

describe('usePhoneSheet', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('is true below the sm breakpoint, asking the shared query', async () => {
    const asked = stubMatchMedia(true)

    expect(await renderFlag()).toBe('true')
    expect(asked).toContain(PHONE_SHEET_QUERY)
  })

  it('is false from the sm breakpoint up', async () => {
    stubMatchMedia(false)

    expect(await renderFlag()).toBe('false')
  })
})
