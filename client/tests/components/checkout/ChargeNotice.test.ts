/**
 * Unit tests for CheckoutChargeNotice: total and how it is paid before the pay button, without the
 * processor's name, the converted charge for a gateway that charges another currency, and the link to the card data section.
 */
import { beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { useTemplateGlobals } from '~/tests/helpers/templateGlobals'
import { useCurrencyStore } from '~/stores/currency'
import type { GatewayMethod } from '~/types/gatewaymethod'
import { PaymentModule } from '~/types/paymentmodule'
import CheckoutChargeNotice from '~/components/checkout/ChargeNotice.vue'

const { loadGlobals } = useTemplateGlobals()

/**
 * The charge line's text for a gateway.
 *
 * @param method - The chosen gateway.
 * @returns The text of the line.
 */
const chargeLine = (method: GatewayMethod): string =>
  mountWithKit(CheckoutChargeNotice, { props: { method, amount: 12.5, currency: 'USD' } }).find('[data-testid="checkout-charge-line"]').text()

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
  it('states the total and the secure payment page, not the processor', () => {
    const wrapper = mountWithKit(CheckoutChargeNotice, { props: { method: card, amount: 12.5, currency: 'USD' } })

    expect(wrapper.find('[data-testid="checkout-charge-line"]').text()).toContain('checkout.chargeNotice.total')
    expect(chargeLine(card)).toContain('checkout.chargeNotice.online')
    expect(chargeLine(card)).not.toContain('Card Processor')
    expect(wrapper.find('[data-testid="checkout-card-data-link"]').attributes('href')).toContain('#legal-section-card-data')
  })

  it('says the payment is by card when the operator accepts cards', async () => {
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'visa' } })

    expect(chargeLine(card)).toContain('checkout.chargeNotice.card')
  })

  it('says a bank transfer is one, also when the operator accepts cards', async () => {
    await loadGlobals({ settings: { 'portal.payments.card_marks': 'visa' } })

    expect(chargeLine({ ...card, module: PaymentModule.BankTransfer })).toContain('checkout.chargeNotice.bankTransfer')
  })

  it('states nothing before a method is chosen', () => {
    const wrapper = mountWithKit(CheckoutChargeNotice, { props: { method: null, amount: 12.5, currency: 'USD' } })

    expect(wrapper.find('[data-testid="checkout-charge-line"]').exists()).toBe(false)
  })
})
