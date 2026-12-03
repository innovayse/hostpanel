/**
 * The drawn form of each contact channel icon, from the panel's own line icons.
 */
import { ContactChannelIcon } from '@/lib/contactChannels'
import { Icon } from '@/lib/icons'

/** Inner SVG markup of each generic contact channel symbol. */
export const CONTACT_CHANNEL_ICON_MARKUP: Readonly<Record<ContactChannelIcon, string>> = {
  [ContactChannelIcon.Chat]: Icon.Chat,
  [ContactChannelIcon.Phone]: '<path d="M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72 12.84 12.84 0 0 0 .7 2.81 2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45 12.84 12.84 0 0 0 2.81.7A2 2 0 0 1 22 16.92z"/>',
  [ContactChannelIcon.Mail]: Icon.Mail,
  [ContactChannelIcon.Message]: '<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>',
  [ContactChannelIcon.Send]: Icon.Send,
  [ContactChannelIcon.Globe]: Icon.Globe,
  [ContactChannelIcon.MapPin]: '<path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z"/><circle cx="12" cy="10" r="3"/>',
  [ContactChannelIcon.Calendar]: Icon.Calendar,
}
