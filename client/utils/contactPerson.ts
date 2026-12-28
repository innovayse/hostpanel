/**
 * The person forms (a domain's role contacts, an order's payer) and what they start from.
 *
 * @module utils/contactPerson
 */

import type { ClientUser } from '~/types/clientuser'
import type { ContactPerson } from '~/types/contactperson'

/**
 * Creates a person with every field empty.
 *
 * @returns A fresh object, never shared between forms.
 */
export const emptyPerson = (): ContactPerson => ({ firstName: '', lastName: '', phone: '', email: '' })

/**
 * Takes the account's own details as the person a form starts from.
 *
 * @param profile - The signed-in account; null while it is unread.
 * @returns The person; empty fields where the account has none.
 */
export const personFromProfile = (profile: ClientUser | null): ContactPerson => profile
  ? { firstName: profile.firstName, lastName: profile.lastName, phone: profile.phone ?? '', email: profile.email }
  : emptyPerson()

/**
 * Picks the refusals of one person out of the API's field errors.
 *
 * @param errors - Every refused field by its path, such as `payer.phone`.
 * @param prefix - The path of the person, such as `payer`.
 * @returns The refusals by the person's own field name.
 */
export const personErrors = (
  errors: Record<string, string>,
  prefix: string
): Partial<Record<keyof ContactPerson, string>> => {
  const result: Partial<Record<keyof ContactPerson, string>> = {}
  for (const field of ['firstName', 'lastName', 'phone', 'email'] as const) {
    const refusal = errors[`${prefix}.${field}`]
    if (refusal !== undefined) {
      result[field] = refusal
    }
  }
  return result
}
