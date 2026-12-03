/**
 * Icons an operator may pick for a contact channel.
 *
 * @module types/contactchannelicon
 */

/**
 * The closed set of generic symbols a contact channel entry may name. No brand marks: the operator
 * names the service in the label and the icon only says what kind of action it is. The wire values are
 * the ones the backend accepts (`ContactChannelList.Icons`); the admin panel keeps the same list.
 */
export enum ContactChannelIcon {
  /** A speech bubble: chat with the operator. */
  Chat = 'chat',
  /** A handset: call the operator. */
  Phone = 'phone',
  /** An envelope: write to the operator. */
  Mail = 'mail',
  /** A square speech bubble: message the operator. */
  Message = 'message',
  /** A paper plane: send a message. */
  Send = 'send',
  /** A globe: a website or community page. */
  Globe = 'globe',
  /** A map pin: a place to visit. */
  MapPin = 'map-pin',
  /** A calendar: book a time. */
  Calendar = 'calendar'
}
