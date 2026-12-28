/**
 * The roles a domain keeps a contact for, beside the registrant.
 *
 * @module types/domaincontactrole
 */

/** A contact role, by the name the API uses for it. */
export enum DomainContactRole {
  /** Who decides about the domain. */
  Administrative = 'administrative',
  /** Who looks after its DNS and servers. */
  Technical = 'technical',
  /** Who pays for it. */
  Financial = 'financial',
}
