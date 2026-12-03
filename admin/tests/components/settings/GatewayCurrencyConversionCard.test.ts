/**
 * Tests for GatewayCurrencyConversionCard: the stored list ticks its gateways, ticking or unticking saves the
 * sorted module ids, an empty row allows none, an unseeded row is replaced by a notice, and the rate age field saves
 * only a whole number of hours from 1 to 720.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import GatewayCurrencyConversionCard from '@/components/settings/GatewayCurrencyConversionCard.vue'
import { BillingSettingKey } from '@/types/setting'
import type { Setting, SettingSave } from '@/types/setting'
import { mountScreen } from '../../helpers/mount'

/** The save callback the card is given; it answers that the value was stored. */
const save = vi.fn<SettingSave>(async () => ({ saved: true, error: null }))

beforeEach(() => {
  save.mockReset()
  save.mockResolvedValue({ saved: true, error: null })
})

/** Two installed payment gateways. */
const gateways = [
  { module: 'card-pay', name: 'Card Pay' },
  { module: 'wallet-pay', name: 'Wallet Pay' },
]

/**
 * Builds the props of the card for one stored value.
 *
 * @param value - The stored value of the row, or null for a row the server never seeded.
 * @returns The props.
 */
const propsFor = (value: string | null) => ({
  settings: (value === null ? [] : [{ id: 31, key: BillingSettingKey.GatewayCurrencyConversionModules, value }]) as Setting[],
  save,
  gateways,
})

describe('GatewayCurrencyConversionCard', () => {
  it('ticks the gateways the stored list allows', async () => {
    const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, propsFor('wallet-pay'))

    expect(wrapper.get('[data-testid="gateway-currency-conversion-wallet-pay"]').attributes('aria-checked')).toBe('true')
    expect(wrapper.get('[data-testid="gateway-currency-conversion-card-pay"]').attributes('aria-checked')).toBe('false')
  })

  it('allows no gateway for an empty row', async () => {
    const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, propsFor(''))

    expect(wrapper.get('[data-testid="gateway-currency-conversion-card-pay"]').attributes('aria-checked')).toBe('false')
    expect(wrapper.get('[data-testid="gateway-currency-conversion-wallet-pay"]').attributes('aria-checked')).toBe('false')
  })

  it('saves the ticked gateways as sorted module ids', async () => {
    const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, propsFor('wallet-pay'))

    await wrapper.get('[data-testid="gateway-currency-conversion-card-pay"]').trigger('click')
    await wrapper.get('[data-testid="gateway-currency-conversion-save"]').trigger('click')

    expect(save.mock.calls).toEqual([[31, 'card-pay,wallet-pay']])
  })

  it('saves an empty list when the last gateway is unticked', async () => {
    const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, propsFor('wallet-pay'))

    await wrapper.get('[data-testid="gateway-currency-conversion-wallet-pay"]').trigger('click')
    await wrapper.get('[data-testid="gateway-currency-conversion-save"]').trigger('click')

    expect(save.mock.calls).toEqual([[31, '']])
  })

  it('shows a notice instead of the list for a row the server never seeded', async () => {
    const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, propsFor(null))

    expect(wrapper.find('[data-testid="gateway-currency-conversion-not-seeded"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="gateway-currency-conversion-save"]').exists()).toBe(false)
  })

  describe('oldest exchange rate', () => {
    /**
     * Builds the props with both rows seeded.
     *
     * @param age - The stored age, in hours.
     * @returns The props.
     */
    const withAge = (age: string) => ({
      ...propsFor('wallet-pay'),
      settings: [
        { id: 31, key: BillingSettingKey.GatewayCurrencyConversionModules, value: 'wallet-pay' },
        { id: 32, key: BillingSettingKey.GatewayCurrencyConversionMaxRateAgeHours, value: age },
      ] as Setting[],
    })

    it('shows the stored age and saves an edited one', async () => {
      const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, withAge('48'))

      const input = wrapper.get('[data-testid="gateway-currency-conversion-max-age"]')
      expect((input.element as HTMLInputElement).value).toBe('48')

      await input.setValue('72')
      await wrapper.get('[data-testid="gateway-currency-conversion-max-age-save"]').trigger('click')

      expect(save.mock.calls).toEqual([[32, '72']])
    })

    it.each(['0', '721', '1.5', ''])('flags %j and does not save it', async (typed) => {
      const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, withAge('48'))

      await wrapper.get('[data-testid="gateway-currency-conversion-max-age"]').setValue(typed)
      await wrapper.get('[data-testid="gateway-currency-conversion-max-age-save"]').trigger('click')

      expect(wrapper.find('[data-testid="gateway-currency-conversion-max-age-invalid"]').exists()).toBe(true)
      expect(save).not.toHaveBeenCalled()
    })

    it('shows a notice for an age row the server never seeded', async () => {
      const { wrapper } = await mountScreen(GatewayCurrencyConversionCard, propsFor('wallet-pay'))

      expect(wrapper.find('[data-testid="gateway-currency-conversion-max-age-not-seeded"]').exists()).toBe(true)
      expect(wrapper.find('[data-testid="gateway-currency-conversion-max-age"]').exists()).toBe(false)
    })
  })
})
