/**
 * What a reader has chosen and typed in the domain contacts block of an order.
 *
 * @module types/domainrolesselection
 */

import type { DomainContactRole } from '~/types/domaincontactrole'
import type { DomainRolesChoice } from '~/types/domainroleschoice'
import type { DomainRoleContact } from '~/types/domainrolecontacts'

/** What a reader has chosen and typed in the domain contacts block of an order. */
export interface DomainRolesSelection {
  /** Who holds the roles. */
  choice: DomainRolesChoice
  /** The contact of each role edited by hand; a role that was not follows the account owner. */
  named: Partial<Record<DomainContactRole, DomainRoleContact>>
}
