/**
 * What a checkout page hands `stores/checkout.ts` `placeOrder`; the page owns the form.
 *
 * @module types/placeorderinput
 */

import type { ContactPerson } from '~/types/contactperson'
import type { DomainRoleContactsInput } from '~/types/domainrolecontacts'
import type { GuestDetails } from '~/types/guestdetails'

/** What a checkout page hands `stores/checkout.ts` `placeOrder`; the page owns the form. */
export interface PlaceOrderInput {
  /** The guest's details; ignored when the visitor is signed in. */
  guest: GuestDetails
  /** Who pays the order; always sent. */
  payer: ContactPerson
  /** Who holds the roles of the domains the order creates; absent when it creates none or names nobody. */
  domainContacts?: DomainRoleContactsInput
  /**
   * Asks the payer whether to pay a total that differs from the one the cart showed.
   *
   * @param shown - The total the cart showed, formatted.
   * @param charged - The total the backend billed, formatted.
   * @returns True when the payer agrees to pay the billed total.
   */
  confirmTotalChange: (shown: string, charged: string) => boolean
  /**
   * Turns a site path into the visitor's localised path; a store has no router.
   *
   * @param path - A path such as `/invoices`, optionally with a query string.
   * @returns The same path under the active language.
   */
  localizePath: (path: string) => string
}
