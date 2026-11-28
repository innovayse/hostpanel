/**
 * Pinia store of the readable names of the stored gateway ids.
 *
 * A gateway plugin records a payment under its plugin id, which may name a plugin that is no longer installed. The
 * server names every such id once (the installed plugin, the registry listing, or the id made readable) and this store
 * holds that answer for every page that shows a payment method.
 *
 * @module stores/paymentmethodnames
 */

import { defineStore } from 'pinia'
import { useBillingApi } from '~/composables/apis/useBillingApi'
import type { PaymentMethodName } from '~/types/paymentmethodname'

/**
 * The payment method names store.
 *
 * @returns The names, the loader and the lookup.
 */
export const usePaymentMethodNamesStore = defineStore('paymentMethodNames', {
  state: () => ({
    /** The name of each stored gateway id; empty until {@link load} has read it. */
    names: [] as PaymentMethodName[],
    /** True while the names are being read. */
    loading: false
  }),

  getters: {
    /**
     * Names a stored payment method: a gateway id by the name the server gave it, compared without case; any other
     * method (a built-in one, stored as its display text) as stored.
     *
     * @returns A function taking the stored method and returning the name to show.
     */
    label: state => (method: string): string =>
      state.names.find(entry => entry.method.toLowerCase() === method.toLowerCase())?.name ?? method
  },

  actions: {
    /**
     * Reads the names unless they are held or being read. A failed read leaves them empty, and {@link label} then
     * shows each method as stored.
     *
     * @returns Resolves once the request is over.
     */
    async load(): Promise<void> {
      if (this.names.length > 0 || this.loading) {
        return
      }
      this.loading = true
      try {
        this.names = await useBillingApi().fetchPaymentMethodNames()
      } catch {
        // The names only make a stored id readable; without them the page still shows the id.
      } finally {
        this.loading = false
      }
    }
  }
})
