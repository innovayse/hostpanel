/**
 * The directory of the share cards generated from the operator's uploaded logo.
 *
 * @module composables/useBrandShareCard
 */

import { PortalSettingKey } from '~/constants/portalSettingKey'
import { brandShareCardDir } from '~/utils/shareImage'

/**
 * Reads the logo settings and answers where their share cards live.
 *
 * @returns The card directory ending in `/`, or `''` when no generated upload is set and the
 * bundled card applies.
 */
export const useBrandShareCard = () => {
  const { get } = usePortalSettings()

  /** The card directory, or `''`. */
  const cardDir = computed(() => brandShareCardDir(
    get(PortalSettingKey.LogoDark, 'portalLogoDark'),
    get(PortalSettingKey.Logo, 'portalLogo'),
  ))

  return { cardDir }
}
