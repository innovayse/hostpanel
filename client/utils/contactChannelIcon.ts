/**
 * The drawn form of each contact channel icon.
 *
 * @module utils/contactChannelIcon
 */

import { Calendar, Globe, Mail, MapPin, MessageCircle, MessageSquare, Phone, Send } from 'lucide-vue-next'
import type { Component } from 'vue'
import { ContactChannelIcon } from '~/types/contactchannelicon'

/** The icon component of each generic symbol; the one place the symbols are tied to a drawing. */
export const CONTACT_CHANNEL_ICON_COMPONENTS: Readonly<Record<ContactChannelIcon, Component>> = {
  [ContactChannelIcon.Chat]: MessageCircle,
  [ContactChannelIcon.Phone]: Phone,
  [ContactChannelIcon.Mail]: Mail,
  [ContactChannelIcon.Message]: MessageSquare,
  [ContactChannelIcon.Send]: Send,
  [ContactChannelIcon.Globe]: Globe,
  [ContactChannelIcon.MapPin]: MapPin,
  [ContactChannelIcon.Calendar]: Calendar
}
