/**
 * The drawn form of each contact channel icon, from the panel's own line icons.
 */
import { ContactChannelIcon } from '@/lib/contactChannels'
import { Icon } from '@/lib/icons'

/** Inner SVG markup of each generic contact channel symbol. */
export const CONTACT_CHANNEL_ICON_MARKUP: Readonly<Record<ContactChannelIcon, string>> = {
  [ContactChannelIcon.Chat]: Icon.Chat,
  [ContactChannelIcon.Phone]: Icon.Phone,
  [ContactChannelIcon.Mail]: Icon.Mail,
  [ContactChannelIcon.Message]: Icon.Message,
  [ContactChannelIcon.Send]: Icon.Send,
  [ContactChannelIcon.Globe]: Icon.Globe,
  [ContactChannelIcon.MapPin]: Icon.MapPin,
  [ContactChannelIcon.Calendar]: Icon.Calendar,
}
