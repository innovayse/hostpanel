/**
 * Tests for useCurrencyFilterOptions: the "all currencies" choice comes first, then each enabled currency by code, and
 * the loader reads the currencies store.
 */
import { describe, expect, it } from 'vitest'
import { defineComponent, h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { useCurrencyFilterOptions } from '@/composables/useCurrencyFilterOptions'
import { json } from '../helpers/fetch'
import { mountScreen } from '../helpers/mount'
import { stubRouteTable } from '../helpers/routes'

/** A currency row with only what the filter reads. */
const currency = (code: string, isEnabled: boolean) => ({
  code, numeric: '000', prefix: '', suffix: '', decimals: 2, rateToBase: 1, isBase: false, isEnabled, rateUpdatedAt: null, isRateManual: false,
})

/** A host that loads the options and prints them as `value:label` pairs. */
const Host = defineComponent({
  /**
   * Loads the currencies on mount and draws the options.
   *
   * @returns The render function.
   */
  setup() {
    const { options, load } = useCurrencyFilterOptions()
    void load()
    return () => h('p', { 'data-testid': 'options' }, options.value.map((option) => `${option.value}:${option.label}`).join('|'))
  },
})

describe('useCurrencyFilterOptions', () => {
  it('offers every currency first, then each enabled currency by code', async () => {
    stubRouteTable({ 'GET /admin/currencies': () => json([currency('USD', true), currency('EUR', false), currency('AMD', true)]) })
    const { wrapper } = await mountScreen(Host)
    await flushPromises()

    expect(wrapper.get('[data-testid="options"]').text()).toBe(':All currencies|USD:USD|AMD:AMD')
  })
})