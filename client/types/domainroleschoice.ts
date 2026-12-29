/**
 * Who holds the roles of the domains an order creates.
 *
 * @module types/domainroleschoice
 */

/** Who holds the roles of the domains an order creates. */
export enum DomainRolesChoice {
  /** The account owner holds all three. */
  Owner = 'owner',
  /** A person is named for each role. */
  Named = 'named',
}
