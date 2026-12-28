/**
 * A domain's administrative, technical and financial contacts
 * (`GET` and `PUT /api/me/domains/{id}/contacts`).
 *
 * @module types/domainrolecontacts
 */

import type { ContactPerson } from '~/types/contactperson'
import type { DomainContactRole } from '~/types/domaincontactrole'

/** The stored contact of each role; null until one is saved. */
export type DomainRoleContacts = Record<DomainContactRole, ContactPerson | null>

/** A person for every role, as the form holds them and a save sends them. */
export type DomainRoleContactsInput = Record<DomainContactRole, ContactPerson>
