/**
 * One way to reach the operator, as the storefront renders it.
 *
 * @module types/contactchannel
 */

import type { ContactChannelIcon } from '~/types/contactchannelicon'

/** One entry of the operator's `portal.contact.channels` list, already checked. */
export interface ContactChannel {
  /** Visible name of the channel. */
  label: string
  /** The generic symbol drawn beside the label. */
  icon: ContactChannelIcon
  /** Where the link goes: `https`, `mailto` or `tel`. */
  url: string
  /** Short line shown on hover and read out by assistive technology; empty when the operator wrote none. */
  hint: string
  /** Whether the link leaves the site (`https`) and so opens in a new tab; `mailto` and `tel` hand over to an app. */
  external: boolean
}
