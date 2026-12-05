/**
 * One-time migration of values stored under a legacy localStorage key.
 *
 * @module utils/legacyStorage
 */

import { LEGACY_STORAGE_KEYS } from '~/constants/storageKeys'

/**
 * Moves the value of `key`'s legacy key to `key` when `key` is absent, then removes the legacy key.
 *
 * Client-side only: a no-op without `localStorage` (SSR). Blocked or failing storage is ignored.
 * Call it before reading `key`.
 *
 * @param key - The current storage key (one of the {@link LEGACY_STORAGE_KEYS} targets).
 */
export const migrateLegacyStorageKey = (key: string): void => {
  const legacy = LEGACY_STORAGE_KEYS[key]
  if (!legacy || typeof localStorage === 'undefined') {
    return
  }
  try {
    const value = localStorage.getItem(legacy)
    if (value === null) {
      return
    }
    if (localStorage.getItem(key) === null) {
      localStorage.setItem(key, value)
    }
    localStorage.removeItem(legacy)
  } catch {
    // ignore corrupt/blocked storage
  }
}
