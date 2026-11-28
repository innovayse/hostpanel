/**
 * Names the payment method an invoice or a transaction stores.
 *
 * A built-in method is stored under its own name and shown with its translation. A gateway plugin records a payment
 * under its plugin id, so that id is named with the plugin's display name from the plugin list the Plugins page already
 * reads; nothing about a gateway is written into the interface. A method no loaded plugin owns is shown as stored.
 */

import { onMounted } from 'vue'
import { GATEWAY_OPTIONS, TRANSACTION_METHOD_OPTIONS } from '@/lib/constants'
import type { SelectOption } from '@/lib/constants'
import { usePluginsStore } from '@/stores/plugins'
import { PluginType } from '@/types/plugin'

/** What {@link usePaymentMethodLabel} hands back. */
export interface PaymentMethodLabel {
  /**
   * Names a stored payment method.
   *
   * @param method - The method as the API sent it.
   * @returns The translation of a built-in method, the display name of the payment plugin whose id it is, or the method itself.
   */
  labelOf: (method: string) => string
}

/** The built-in methods with their translated names, read when a label is asked for. */
const BUILT_IN_METHODS: ReadonlyArray<SelectOption> = [...GATEWAY_OPTIONS, ...TRANSACTION_METHOD_OPTIONS]

/**
 * Creates the payment method namer and loads the installed plugins once the calling component is mounted, unless the
 * plugins store already holds them or is reading them.
 *
 * @returns The name lookup, reactive on the plugin list.
 */
export const usePaymentMethodLabel = (): PaymentMethodLabel => {
  const store = usePluginsStore()

  onMounted(async () => {
    if (store.plugins.length === 0 && !store.loading) {
      await store.fetchAll()
    }
  })

  /**
   * Names a stored payment method; plugin ids are lower case and older rows are not.
   *
   * @param method - The method as the API sent it.
   * @returns The translation of a built-in method, the display name of the payment plugin whose id it is, or the method itself.
   */
  const labelOf = (method: string): string =>
    BUILT_IN_METHODS.find(option => option.value === method)?.label
    ?? store.plugins.find(plugin =>
      plugin.type.toLowerCase() === PluginType.Payment.toLowerCase() && plugin.id.toLowerCase() === method.toLowerCase())?.name
    ?? method

  return { labelOf }
}
