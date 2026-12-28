/**
 * The rules of the payer block: what a fresh choice is and which person it stands for.
 *
 * @module utils/payer
 */

import type { ContactPerson } from '~/types/contactperson'
import { PayerChoice } from '~/types/payerchoice'
import type { PayerSelection } from '~/types/payerselection'

/**
 * Creates the choice a payer block starts from: the account owner pays.
 *
 * @returns A fresh object, never shared between forms.
 */
export const emptyPayerSelection = (): PayerSelection => ({ choice: PayerChoice.Self, own: null, other: null })

/**
 * Takes the person the order is sent with. Both choices start from the account's details and keep
 * their own edits, so switching the choice never carries one person's details over to the other.
 * For the owner only the edited fields are kept, so a later change of the account shows in the rest.
 *
 * @param selection - What the reader chose and typed.
 * @param account - The account owner's details.
 * @returns The payer.
 */
export const payerOf = (selection: PayerSelection, account: ContactPerson): ContactPerson =>
  selection.choice === PayerChoice.Self ? { ...account, ...selection.own } : selection.other ?? account

/**
 * Tells whether a person has all four details the API requires of a payer.
 *
 * @param person - The person.
 * @returns True when no field is blank.
 */
export const isPersonComplete = (person: ContactPerson): boolean =>
  [person.firstName, person.lastName, person.phone, person.email].every(value => !!value?.trim())

/**
 * Tells whether two persons have the same details.
 *
 * @param first - One person.
 * @param second - The other.
 * @returns True when all four fields are equal.
 */
export const isSamePerson = (first: ContactPerson, second: ContactPerson): boolean =>
  first.firstName === second.firstName && first.lastName === second.lastName
  && first.phone === second.phone && first.email === second.email
