/**
 * A person to reach, by name, phone and email, as the API takes and answers it
 * (`ContactPersonDto`): a domain's administrative, technical or financial contact, or the payer
 * of an order.
 *
 * @module types/contactperson
 */

/** A person to reach, by name, phone and email. */
export interface ContactPerson {
  /** First name. */
  firstName: string
  /** Last name. */
  lastName: string
  /** Phone number in international format; null when the account it was taken from has none. */
  phone: string | null
  /** E-mail address. */
  email: string
}
