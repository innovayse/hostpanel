/**
 * Pinia store for the operator's configured billing currencies and the current payer's
 * currency.
 *
 * Loads `GET /api/portal/public/billing-currencies` once and derives {@link payerCode}: the
 * signed-in client's own currency when there is one, else the guest's chosen currency
 * (persisted in localStorage, validated against the loaded list), else the base currency.
 * Nothing here converts an amount: every price on the storefront is a stored price in one of
 * these currencies, formatted with `utils/formatMoney.ts`.
 *
 * @module stores/currency
 */

import { defineStore } from 'pinia'
import { CURRENCY_STORAGE_KEY } from '~/constants/storageKeys'
import { useCurrencyApi } from '~/composables/apis/useCurrencyApi'
import { useClientStore } from '~/stores/client'
import type { BillingCurrency } from '~/types/currency'
import type { MoneyCurrency } from '~/utils/formatMoney'

/**
 * Central store for the billing currencies and the payer's chosen one.
 *
 * @returns The currency state and the actions that change it.
 */
export const useCurrencyStore = defineStore('currency', {
  state: () => ({
    /** Every currency a visitor may be billed in, base first. Empty until {@link load}. */
    currencies: [] as BillingCurrency[],
    /** True once {@link currencies} reflects the server's answer. */
    loaded: false,
    /** True while the initial load is in flight. */
    loading: false,
    /** The guest's chosen currency code, or null when none has been chosen (yet). */
    selectedCode: null as string | null
  }),

  getters: {
    /** The base currency's code, or null before {@link load} resolves. */
    baseCode: (state): string | null =>
      state.currencies.find(c => c.isBase)?.code ?? null,

    /**
     * The currency the current visitor is billed in.
     *
     * Mirrors `PayerCurrencyResolver.ForCallerAsync` on the backend. A signed-in client is priced
     * in their recorded currency when it is a configured one, else in the base currency, and
     * never in a guest selection (the API ignores the `currency` query for them, so taking the
     * selection here would format their prices with another currency's sign). A guest gets
     * their chosen currency when it is still a loaded code, else the base currency.
     */
    payerCode(state): string | null {
      const user = useClientStore().user
      if (user) {
        const recorded = user.currency
        return recorded && state.currencies.some(c => c.code === recorded) ? recorded : this.baseCode
      }

      if (state.selectedCode && state.currencies.some(c => c.code === state.selectedCode)) {
        return state.selectedCode
      }

      return this.baseCode
    },

    /**
     * True when a client is signed in: their currency is decided by their record (or the base).
     *
     * The backend prices a signed-in caller in that currency and ignores any `currency`
     * query, so the storefront shows it read-only instead of offering a switcher.
     */
    isFixed: (): boolean => Boolean(useClientStore().user),

    /** The full {@link BillingCurrency} row for {@link payerCode}, or null before it resolves. */
    payerCurrency(): BillingCurrency | null {
      return this.currencyFor(this.payerCode)
    },

    /**
     * Looks up one currency's row by code.
     *
     * @returns A function taking a code and returning its row, or null when unknown.
     */
    currencyFor: (state) => (code: string | null | undefined): BillingCurrency | null =>
      state.currencies.find(c => c.code === code) ?? null,

    /**
     * Looks up one currency's row by code, shaped for `formatMoney`.
     *
     * Falls back to two decimals and no symbol rather than throwing, so a page that has not
     * yet loaded {@link currencies}, or is passed a code the list does not carry, still
     * renders a plain number instead of crashing.
     *
     * @returns A function taking a code and returning a {@link MoneyCurrency}.
     */
    moneyCurrencyFor: (state) => (code: string | null | undefined): MoneyCurrency => {
      const found = state.currencies.find(c => c.code === code)
      return found ?? { code: code ?? undefined, prefix: '', suffix: '', decimals: 2 }
    }
  },

  actions: {
    /**
     * Restores the guest's previously chosen currency from localStorage.
     * Must be called client-side only (e.g. in `onMounted`); validated once {@link load} has run.
     *
     * While the page is still hydrating the restore waits until the app is ready: a data read
     * that follows the payer's currency does not re-run for a change made during hydration, and
     * the server-rendered prices (in the base currency) would stay on screen.
     */
    init() {
      if (!import.meta.client) {
        return
      }
      const restore = (): void => {
        try {
          this.selectedCode = localStorage.getItem(CURRENCY_STORAGE_KEY)
        } catch {
          // ignore corrupt/blocked storage
        }
      }
      if (useNuxtApp().isHydrating) {
        onNuxtReady(restore)
        return
      }
      restore()
    },

    /**
     * Sets the guest's chosen currency and persists it.
     *
     * @param code - The currency code to select. Only meaningful for a guest: a signed-in
     * client's currency is fixed ({@link isFixed}), so the call is a no-op for them.
     */
    select(code: string) {
      if (this.isFixed) {
        return
      }
      this.selectedCode = code
      if (!import.meta.client) {
        return
      }
      try {
        localStorage.setItem(CURRENCY_STORAGE_KEY, code)
      } catch {
        // ignore quota/blocked storage
      }
    },

    /**
     * Loads the configured billing currencies from the server. No-ops if already loaded
     * unless `force` is true.
     *
     * @param force - Set true to bypass the loaded cache.
     * @returns Promise that resolves once {@link currencies} reflects the server's answer.
     */
    async load(force = false): Promise<void> {
      if (this.loaded && !force) {
        return
      }
      this.loading = true
      try {
        this.currencies = await useCurrencyApi().loadBillingCurrencies()
        this.loaded = true
      } catch {
        // Currencies failing to load is not fatal to the page rendering: formatMoney and the
        // getters above all degrade to a plain number rather than throwing.
      } finally {
        this.loading = false
      }
    }
  }
})
