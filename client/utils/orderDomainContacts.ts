/**
 * The rules of the domain contacts block of an order: what a fresh choice is and which people it
 * stands for.
 *
 * @module utils/orderDomainContacts
 */

import type { ContactPerson } from '~/types/contactperson'
import { DomainContactRole } from '~/types/domaincontactrole'
import { DomainRolesChoice } from '~/types/domainroleschoice'
import type { DomainRolesSelection } from '~/types/domainrolesselection'
import type { DomainRoleContact, DomainRoleContactsInput } from '~/types/domainrolecontacts'
import { isPersonComplete } from '~/utils/payer'

/**
 * Creates the choice a block starts from: the account owner holds every role.
 *
 * @returns A fresh object, never shared between forms.
 */
export const emptyDomainRolesSelection = (): DomainRolesSelection => ({ choice: DomainRolesChoice.Owner, named: {} })

/**
 * Takes the contact a role shows: what was typed for it, else the account owner with nothing agreed to.
 *
 * @param selection - What the reader chose and typed.
 * @param role - The role.
 * @param owner - The account owner's details.
 * @returns The contact.
 */
export const domainContactOf = (
  selection: DomainRolesSelection,
  role: DomainContactRole,
  owner: ContactPerson
): DomainRoleContact => selection.named[role] ?? { ...owner, shareWithRegistry: false, publishInWhois: false }

/**
 * Takes the contacts an order is sent with. The owner's details go only when all four are known: a
 * role needs each of them, and an order must not fail over a contact nobody was asked for.
 *
 * @param selection - What the reader chose and typed.
 * @param owner - The account owner's details.
 * @returns The contact of every role; undefined when the order names nobody.
 */
export const orderDomainContacts = (
  selection: DomainRolesSelection,
  owner: ContactPerson
): DomainRoleContactsInput | undefined => {
  const isOwner = selection.choice === DomainRolesChoice.Owner
  if (isOwner && !isPersonComplete(owner)) {
    return undefined
  }
  const source = isOwner ? emptyDomainRolesSelection() : selection
  return {
    administrative: domainContactOf(source, DomainContactRole.Administrative, owner),
    technical: domainContactOf(source, DomainContactRole.Technical, owner),
    financial: domainContactOf(source, DomainContactRole.Financial, owner),
  }
}
