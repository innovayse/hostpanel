/**
 * Browser storage keys the storefront persists state under, and the legacy keys they replace.
 *
 * Keys are vendor-neutral. The legacy keys are what earlier builds wrote; they are read once by
 * `migrateLegacyStorageKey` so existing visitors keep their cart and chosen currency.
 *
 * @module constants/storageKeys
 */

/** localStorage key the cart lines are persisted under. */
export const CART_STORAGE_KEY = 'hostpanel_cart'

/** localStorage key the bundle the cart was filled from is persisted under. */
export const CART_BUNDLE_STORAGE_KEY = 'hostpanel_cart_bundle'

/** localStorage key the guest's chosen currency is persisted under. */
export const CURRENCY_STORAGE_KEY = 'hostpanel_currency'

/** Legacy keys of earlier builds, keyed by the key that replaced them. */
export const LEGACY_STORAGE_KEYS: Readonly<Record<string, string>> = {
  [CART_STORAGE_KEY]: 'innovayse_cart',
  [CART_BUNDLE_STORAGE_KEY]: 'innovayse_cart_bundle',
  [CURRENCY_STORAGE_KEY]: 'innovayse_currency'
}
