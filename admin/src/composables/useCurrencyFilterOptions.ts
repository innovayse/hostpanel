/**
 * The choices of an income currency filter: every currency first, then each enabled currency by code.
 *
 * Shared by the report filter bar and the dashboard, so both offer the same list read from the same store.
 */

import { computed } from 'vue'
import type { ComputedRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useCurrenciesStore } from '@/stores/currencies'
import type { UiSelectOption } from '@/utils/ui/select'

/** What {@link useCurrencyFilterOptions} hands back. */
export interface CurrencyFilterOptions {
  /** The choices; the empty value means every currency. */
  options: ComputedRef<UiSelectOption<string>[]>
  /** Reads the configured currencies through the currencies store. */
  load: () => Promise<void>
}

/**
 * Builds the choices of an income currency filter.
 *
 * @returns The choices and the loader of the currencies behind them.
 */
export const useCurrencyFilterOptions = (): CurrencyFilterOptions => {
  const { t } = useI18n()
  const store = useCurrenciesStore()

  /** Every currency first, then each enabled currency by code. */
  const options = computed<UiSelectOption<string>[]>(() => [
    { value: '', label: t('shared.allCurrencies') },
    ...store.enabledCurrencies.map(currency => ({ value: currency.code, label: currency.code })),
  ])

  return { options, load: store.fetchAll }
}
