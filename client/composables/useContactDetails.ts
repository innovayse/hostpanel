/**
 * The operator's public contact details, read from the `portal.contact.*` settings.
 *
 * Nothing is written into the product: a fresh install, a self-hoster and the demo each show
 * only what their operator configured, and every item is an empty string (so its row is
 * hidden) when unset.
 *
 * @module composables/useContactDetails
 */

import { PortalSettingKey } from '~/constants/portalSettingKey'
import { HTTPS_PREFIX } from '~/constants/urlScheme'
import { useLocalizedSetting } from '~/composables/useLocalizedSetting'
import { parseContactChannels } from '~/utils/contactChannels'

/**
 * Reads the contact details and derives the link forms the pages need.
 *
 * @returns Reactive email, phone (as written and as a `tel:` target), the operator's contact channels, address and map.
 */
export const useContactDetails = () => {
  const { get } = usePortalSettings()
  const { getLocalized } = useLocalizedSetting()

  /** Address enquiries are sent to; empty when unset. */
  const email = computed(() => get(PortalSettingKey.ContactEmail, 'portalContactEmail'))

  /** Phone number as the operator wrote it, for display; empty when unset. */
  const phone = computed(() => get(PortalSettingKey.ContactPhone, 'portalContactPhone'))

  /** Phone number reduced to the characters a `tel:` link accepts; empty when unset. */
  const phoneLink = computed(() => phone.value.replace(/[^\d+]/g, ''))

  /**
   * The operator's own ways to reach them (chat, messenger, booking page), in their order. The host knows no
   * service by name: each entry carries its label, a generic icon and the finished address; empty when unset.
   */
  const channels = computed(() => parseContactChannels(get(PortalSettingKey.ContactChannels, 'portalContactChannels')))

  /** Office address as the operator wrote it, in the visitor's language when one is set; empty when unset. */
  const address = computed(() => getLocalized({ key: PortalSettingKey.ContactAddress, envKey: 'portalContactAddress' }))

  /** Address of the embedded map; only an `https` address is accepted, otherwise empty. */
  const mapUrl = computed(() => {
    const url = get(PortalSettingKey.ContactMapUrl, 'portalContactMapUrl')
    return url.startsWith(HTTPS_PREFIX) ? url : ''
  })

  return { email, phone, phoneLink, channels, address, mapUrl }
}
