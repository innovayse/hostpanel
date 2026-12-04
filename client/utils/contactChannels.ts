/**
 * Reads the operator's `portal.contact.channels` setting.
 *
 * The backend refuses a list that breaks its rules, so a stored value is already clean. The storefront
 * still checks what it renders: a value written by an older build, a hand-edited row or an environment
 * fallback must never turn into a link with a script scheme, so an entry that fails any check is dropped
 * and the rest of the list is kept.
 *
 * @module utils/contactChannels
 */

import { CONTACT_CHANNEL_MAX_ENTRIES, CONTACT_CHANNEL_SCHEMES } from '~/constants/contactChannel'
import { HTTPS_PREFIX } from '~/constants/urlScheme'
import type { ContactChannel } from '~/types/contactchannel'
import { ContactChannelIcon } from '~/types/contactchannelicon'

/** The icon values, to look a wire value up. */
const ICONS: readonly string[] = Object.values(ContactChannelIcon)

/**
 * Whether an address may be rendered as a link.
 *
 * @param url - The address as stored.
 * @returns True for an `https`, `mailto` or `tel` address with no whitespace or control characters.
 */
export const isAllowedChannelUrl = (url: string): boolean => {
  // eslint-disable-next-line no-control-regex
  if (/[\s\u0000-\u001f\u007f]/.test(url)) {
    return false
  }
  const lower = url.toLowerCase()
  return CONTACT_CHANNEL_SCHEMES.some(scheme => lower.startsWith(scheme) && lower.length > scheme.length)
}

/**
 * Reads one stored entry.
 *
 * @param raw - One element of the parsed list.
 * @returns The entry, or null when it is not an object with a label, a known icon and an allowed address.
 */
const readEntry = (raw: unknown): ContactChannel | null => {
  if (typeof raw !== 'object' || raw === null) {
    return null
  }
  const { label, icon, url, hint } = raw as Record<string, unknown>
  if (typeof label !== 'string' || typeof icon !== 'string' || typeof url !== 'string') {
    return null
  }
  const text = label.trim()
  const address = url.trim()
  if (!text || !ICONS.includes(icon) || !isAllowedChannelUrl(address)) {
    return null
  }
  return {
    label: text,
    icon: icon as ContactChannelIcon,
    url: address,
    hint: typeof hint === 'string' ? hint.trim() : '',
    external: address.toLowerCase().startsWith(HTTPS_PREFIX)
  }
}

/**
 * Parses the stored list.
 *
 * @param raw - The setting's value; empty or malformed text reads as no channels.
 * @returns The usable entries in the operator's order, at most {@link CONTACT_CHANNEL_MAX_ENTRIES}.
 */
export const parseContactChannels = (raw: string): ContactChannel[] => {
  if (!raw) {
    return []
  }
  let parsed: unknown
  try {
    parsed = JSON.parse(raw)
  } catch {
    return []
  }
  if (!Array.isArray(parsed)) {
    return []
  }
  return parsed
    .slice(0, CONTACT_CHANNEL_MAX_ENTRIES)
    .map(readEntry)
    .filter((entry): entry is ContactChannel => entry !== null)
}
