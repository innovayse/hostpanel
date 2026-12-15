/**
 * Unit tests for UiPaymentMarks: the operator's accepted card schemes, known marks only, a mark whose
 * image fails dropped, nothing at all when none is set.
 */
import { existsSync } from 'node:fs'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { useTemplateGlobals } from '~/tests/helpers/templateGlobals'
import UiPaymentMarks from '~/components/ui/UiPaymentMarks.vue'

const { loadGlobals } = useTemplateGlobals()

/** Paths of the images the stand-in browser below failed to load before the component mounted. */
let failed: string[] = []

beforeEach(() => {
  failed = []
  // jsdom loads no images and has no `decode`: reject it for the images a test lists as failed, as a browser does.
  HTMLImageElement.prototype.decode = function (this: HTMLImageElement): Promise<void> {
    return failed.includes(this.getAttribute('src') ?? '') ? Promise.reject(new Error('EncodingError')) : Promise.resolve()
  }
  Object.defineProperty(HTMLImageElement.prototype, 'complete', { configurable: true, get: () => true })
})

afterEach(() => {
  Reflect.deleteProperty(HTMLImageElement.prototype, 'decode')
  Reflect.deleteProperty(HTMLImageElement.prototype, 'complete')
})

describe('UiPaymentMarks', () => {
  it('draws each known accepted mark from its public image, in the operator\'s order', async () => {
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'mastercard, Visa, unknown, visa' } })
    const images = mountWithKit(UiPaymentMarks).findAll('img:not([data-testid$="-dark"])')

    expect(images.map(image => image.attributes('src'))).toEqual(['/img/payments/mastercard.svg', '/img/payments/visa.svg'])
    expect(images.map(image => image.attributes('alt'))).toEqual(['Mastercard', 'Visa'])
  })

  it('swaps a mark to its dark image on a dark page, keeps Mastercard, and leaves the operator\'s own image a light ground', async () => {
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'visa,mastercard,arca,amex' } })
    const wrapper = mountWithKit(UiPaymentMarks)

    for (const mark of ['visa', 'arca']) {
      expect(wrapper.find(`[data-testid="payment-marks-${mark}"]`).classes()).toContain('dark:hidden')
      expect(wrapper.find(`[data-testid="payment-marks-${mark}-dark"]`).attributes('src')).toBe(`/img/payments/${mark}-dark.svg`)
      expect(existsSync(`public/img/payments/${mark}-dark.svg`)).toBe(true)
    }
    for (const mark of ['mastercard', 'amex']) {
      expect(wrapper.find(`[data-testid="payment-marks-${mark}"]`).classes()).not.toContain('dark:hidden')
      expect(wrapper.find(`[data-testid="payment-marks-${mark}-dark"]`).exists()).toBe(false)
    }
    expect(wrapper.findAll('li').map(item => item.classes().includes('dark:bg-on-brand'))).toEqual([false, false, false, true])
  })

  it('drops a mark whose image is not served', async () => {
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'visa,arca' } })
    const wrapper = mountWithKit(UiPaymentMarks)

    await wrapper.find('[data-testid="payment-marks-arca"]').trigger('error')

    expect(wrapper.find('[data-testid="payment-marks-arca"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="payment-marks-visa"]').exists()).toBe(true)
  })

  it('drops a mark whose image already failed before the page was hydrated', async () => {
    failed = ['/img/payments/arca.svg']
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'visa,arca' } })
    const wrapper = mountWithKit(UiPaymentMarks)
    await flushPromises()

    expect(wrapper.find('[data-testid="payment-marks-arca"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="payment-marks-visa"]').exists()).toBe(true)
  })

  it('renders nothing when the operator lists no mark', async () => {
    await loadGlobals()

    expect(mountWithKit(UiPaymentMarks).find('[data-testid="payment-marks"]').exists()).toBe(false)
  })
})
