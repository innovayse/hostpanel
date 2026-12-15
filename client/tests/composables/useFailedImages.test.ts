/**
 * Unit tests for `composables/useFailedImages.ts`: an image that failed before mount is reported, a loaded one
 * and one still loading are not, and an absent root is accepted.
 */
import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { useFailedImages } from '~/composables/useFailedImages'

/** Sources the stand-in browser below failed to load. */
const FAILED = new Set(['/failed.svg', '/loading.svg'])

/**
 * Mounts an element with images and collects the reported ones.
 *
 * @param sources The `src` of each image.
 * @param attached Whether the composable is given the element, or null as when it is not rendered.
 * @returns The sources reported as failed.
 */
const reportedOf = async (sources: string[], attached = true): Promise<(string | null)[]> => {
  const reported: (string | null)[] = []
  mount(defineComponent({
    setup() {
      const root = ref<HTMLElement | null>(null)
      useFailedImages(root, image => reported.push(image.getAttribute('src')))
      return () => h('div', attached ? { ref: root } : {}, sources.map(src => h('img', { src })))
    }
  }))
  await flushPromises()
  return reported
}

describe('useFailedImages', () => {
  beforeEach(() => {
    // jsdom loads no images and has no `decode`: stand in for what a browser reports.
    HTMLImageElement.prototype.decode = function (this: HTMLImageElement): Promise<void> {
      return FAILED.has(this.getAttribute('src') ?? '') ? Promise.reject(new Error('EncodingError')) : Promise.resolve()
    }
    Object.defineProperty(HTMLImageElement.prototype, 'complete', {
      configurable: true,
      get(this: HTMLImageElement) { return this.getAttribute('src') !== '/loading.svg' }
    })
  })

  afterEach(() => {
    Reflect.deleteProperty(HTMLImageElement.prototype, 'decode')
    Reflect.deleteProperty(HTMLImageElement.prototype, 'complete')
  })

  it('reports an image that failed before mount, not a loaded one', async () => {
    expect(await reportedOf(['/ok.svg', '/failed.svg'])).toEqual(['/failed.svg'])
  })

  it('leaves an image that is still loading to the error listener', async () => {
    expect(await reportedOf(['/loading.svg'])).toEqual([])
  })

  it('does nothing when the element is not rendered', async () => {
    expect(await reportedOf(['/failed.svg'], false)).toEqual([])
  })
})
