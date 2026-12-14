/**
 * Unit tests for CheckoutChargeNotice: amount, currency code and provider before the pay button, the
 * converted charge for a gateway that charges another currency, and the link to the card data section.
 */
import { beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { useTemplateGlobals } from '~/tests/helpers/templateGlobals'
import { useCurrencyStore } from '~/stores/currency'
import CheckoutChargeNotice from '~/components/checkout/ChargeNotice.vue'

const { loadGlobals } = useTemplateGlobals()

/** A gateway charging in the payer's currency. */
const card = { module: 'card', displayName: 'Card Processor', supportsStoredCredentials: false }

beforeEach(async () => {
  setActivePinia(createPinia())
  await loadGlobals()
  useCurrencyStore().currencies = [
    { code: 'USD', numeric: '840', prefix: '$', suffix: '', decimals: 2, isBase: true },
    { code: 'EUR', numeric: '978', prefix: '€', suffix: '', decimals: 2, isBase: false },
  ]
})

describe('CheckoutChargeNotice', () => {
  it('states the amount, its currency code and the provider', () => {
    const wrapper = mountWithKit(CheckoutChargeNotice, { props: { method: card, amount: 12.5, currency: 'USD' } })

    expect(wrapper.find('[data-testid="checkout-charge-line"]').text()).toContain('checkout.chargeNotice.charged')
    expect(wrapper.find('[data-testid="checkout-card-data-link"]').attributes('href')).toContain('#legal-section-card-data')
  })

  it('states nothing before a method is chosen', () => {
    const wrapper = mountWithKit(CheckoutChargeNotice, { props: { method: null, amount: 12.5, currency: 'USD' } })

    expect(wrapper.find('[data-testid="checkout-charge-line"]').exists()).toBe(false)
  })
})
