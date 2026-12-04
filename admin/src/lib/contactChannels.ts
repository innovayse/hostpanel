/**
 * The operator's contact channel list (`portal.contact.channels`): reading the stored text, the checks that
 * spare the operator a refused save, and writing it back.
 *
 * The API refuses the same rules (`ContactChannelList` in the backend) and stays the authority; these
 * mirror them by hand so a problem is shown next to the field instead of after the save. The host
 * knows no service by name: an entry is a label, a generic icon, an address and an optional hint.
 */

/** The most entries the list holds. */
export const CONTACT_CHANNEL_MAX_ENTRIES = 10

/** The longest label. */
export const CONTACT_CHANNEL_LABEL_MAX_LENGTH = 60

/** The longest address. */
export const CONTACT_CHANNEL_URL_MAX_LENGTH = 500

/** The longest hint. */
export const CONTACT_CHANNEL_HINT_MAX_LENGTH = 200

/** The generic icons an entry may use; the wire values are the ones the API accepts. */
export const ContactChannelIcon = {
  Chat: 'chat',
  Phone: 'phone',
  Mail: 'mail',
  Message: 'message',
  Send: 'send',
  Globe: 'globe',
  MapPin: 'map-pin',
  Calendar: 'calendar',
} as const

/** One of the icons. */
export type ContactChannelIcon = (typeof ContactChannelIcon)[keyof typeof ContactChannelIcon]

/** The icons in the order the picker lists them. */
export const CONTACT_CHANNEL_ICONS: readonly ContactChannelIcon[] = Object.values(ContactChannelIcon)

/** One entry as the operator edits it. */
export interface ContactChannelEntry {
  /** Visible name of the channel. */
  label: string
  /** The generic symbol beside the label. */
  icon: ContactChannelIcon
  /** Where the link goes: `https`, `mailto` or `tel`. */
  url: string
  /** Short line shown on hover and read out by assistive technology; empty for none. */
  hint: string
}

/** What can be wrong with one entry; the value is the key of the sentence shown under the entry. */
export const ContactChannelProblem = {
  Label: 'label',
  Url: 'url',
  UrlTooLong: 'urlTooLong',
  Hint: 'hint',
} as const

/** One of the problems. */
export type ContactChannelProblem = (typeof ContactChannelProblem)[keyof typeof ContactChannelProblem]

/** A `mailto:` address: one mailbox, then an optional query such as a subject. Mirrors the backend pattern. */
const MAILTO_PATTERN = /^mailto:[^\s@/?#]+@[^\s@/?#]+\.[^\s@/?#]+(\?\S*)?$/i

/** A `tel:` number: an optional plus, then digits with the usual separators. Mirrors the backend pattern. */
const TEL_PATTERN = /^tel:\+?[0-9][0-9().-]{2,29}$/i

/**
 * Whether a text holds a control character (U+0000 to U+001F, or U+007F).
 *
 * @param text - The text to scan.
 * @returns True when any character is a control character.
 */
const hasControl = (text: string): boolean =>
  Array.from(text).some((ch) => {
    const code = ch.charCodeAt(0)
    return code <= 0x1f || code === 0x7f
  })

/**
 * Whether a text holds whitespace or a control character anywhere.
 *
 * @param text - The text to scan.
 * @returns True when any character is whitespace or a control character.
 */
const hasWhitespaceOrControl = (text: string): boolean => /\s/.test(text) || hasControl(text)

/**
 * Whether an address is one the storefront may link: `https`, `mailto` or `tel`.
 *
 * @param url - The address, already trimmed.
 * @returns True for an allowed address.
 */
export const isAllowedContactChannelUrl = (url: string): boolean => {
  if (hasWhitespaceOrControl(url)) {
    return false
  }
  if (/^https:\/\//i.test(url)) {
    // The host sits between "https://" and the first / ? or #; credentials or a backslash there hide the real host.
    const authority = /^[^/?#]*/.exec(url.slice('https://'.length))?.[0] ?? ''
    return authority.length > 0 && !authority.includes('@') && !authority.includes('\\')
  }
  return MAILTO_PATTERN.test(url) || TEL_PATTERN.test(url)
}

/**
 * Lists what is wrong with one entry.
 *
 * @param entry - The entry as typed; surrounding spaces are ignored, as the API trims them.
 * @returns The problems, none for a valid entry.
 */
export const contactChannelProblems = (entry: ContactChannelEntry): ContactChannelProblem[] => {
  const problems: ContactChannelProblem[] = []
  const label = entry.label.trim()
  const url = entry.url.trim()
  const hint = entry.hint.trim()
  if (label.length === 0 || label.length > CONTACT_CHANNEL_LABEL_MAX_LENGTH || hasControl(label)) {
    problems.push(ContactChannelProblem.Label)
  }
  if (url.length > CONTACT_CHANNEL_URL_MAX_LENGTH) {
    problems.push(ContactChannelProblem.UrlTooLong)
  } else if (!isAllowedContactChannelUrl(url)) {
    problems.push(ContactChannelProblem.Url)
  }
  if (hint.length > CONTACT_CHANNEL_HINT_MAX_LENGTH || hasControl(hint)) {
    problems.push(ContactChannelProblem.Hint)
  }
  return problems
}

/**
 * Reads the stored text into entries, leniently: it is for editing, so a half-filled or odd entry is kept
 * as it is for the operator to fix rather than dropped.
 *
 * @param raw - The setting's value; empty or unreadable text reads as no entries.
 * @returns The entries in the stored order.
 */
export const parseContactChannels = (raw: string): ContactChannelEntry[] => {
  if (!raw.trim()) {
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
  return parsed.filter((item): item is Record<string, unknown> => typeof item === 'object' && item !== null).map((item) => ({
    label: typeof item.label === 'string' ? item.label : '',
    icon: CONTACT_CHANNEL_ICONS.find((icon) => icon === item.icon) ?? ContactChannelIcon.Chat,
    url: typeof item.url === 'string' ? item.url : '',
    hint: typeof item.hint === 'string' ? item.hint : '',
  }))
}

/**
 * Writes the entries as the text to save. An empty list is the empty string, which the API takes as "unset".
 *
 * @param entries - The entries in display order.
 * @returns The setting's value.
 */
export const serializeContactChannels = (entries: readonly ContactChannelEntry[]): string =>
  entries.length === 0
    ? ''
    : JSON.stringify(entries.map((entry) => ({
      label: entry.label,
      icon: entry.icon,
      url: entry.url,
      ...(entry.hint.trim() ? { hint: entry.hint } : {}),
    })))
