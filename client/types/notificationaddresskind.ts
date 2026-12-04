/**
 * The kinds of address a client can consent to being notified on.
 *
 * @module types/notificationaddresskind
 */

/** One kind of notification address; the value is the one the backend uses. */
export enum NotificationAddressKind {
  /** The phone number, for text messages. */
  Phone = 'Phone',
  /** The email address, for notifications sent through other channels. */
  Email = 'Email'
}
