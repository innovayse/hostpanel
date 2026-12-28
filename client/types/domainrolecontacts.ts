/**
 * A domain's administrative, technical and financial contacts
 * (`GET` and `PUT /api/me/domains/{id}/contacts`).
 *
 * @module types/domainrolecontacts
 */

import type { ContactPerson } from '~/types/contactperson'
import type { DomainContactRole } from '~/types/domaincontactrole'

/** The holder of one role, with what the person agreed to. */
export interface DomainRoleContact extends ContactPerson {
  /** Whether the details may be sent to the registrar and the registry. */
  shareWithRegistry: boolean
  /** Whether the details may be shown in the public WHOIS record. */
  publishInWhois: boolean
}

/** The stored contact of each role; null until one is saved. */
export type DomainRoleContacts = Record<DomainContactRole, DomainRoleContact | null>

/** A person for every role, as the form holds them and a save sends them. */
export type DomainRoleContactsInput = Record<DomainContactRole, DomainRoleContact>
