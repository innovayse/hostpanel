/**
 * Unit tests for UiPaymentMarks: the operator's accepted card schemes, known marks only, a mark whose
 * image fails dropped, nothing at all when none is set.
 */
import { describe, expect, it } from 'vitest'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { useTemplateGlobals } from '~/tests/helpers/templateGlobals'
import UiPaymentMarks from '~/components/ui/UiPaymentMarks.vue'

const { loadGlobals } = useTemplateGlobals()

describe('UiPaymentMarks', () => {
  it('draws each known accepted mark from its public image, in the operator\'s order', async () => {
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'mastercard, Visa, unknown, visa' } })
    const images = mountWithKit(UiPaymentMarks).findAll('img')

    expect(images.map(image => image.attributes('src'))).toEqual(['/img/payments/mastercard.svg', '/img/payments/visa.svg'])
    expect(images.map(image => image.attributes('alt'))).toEqual(['Mastercard', 'Visa'])
  })

  it('drops a mark whose image is not served', async () => {
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'visa,arca' } })
    const wrapper = mountWithKit(UiPaymentMarks)

    await wrapper.find('[data-testid="payment-marks-arca"]').trigger('error')

    expect(wrapper.find('[data-testid="payment-marks-arca"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="payment-marks-visa"]').exists()).toBe(true)
  })

  it('renders nothing when the operator lists no mark', async () => {
    await loadGlobals()

    expect(mountWithKit(UiPaymentMarks).find('[data-testid="payment-marks"]').exists()).toBe(false)
  })
})
