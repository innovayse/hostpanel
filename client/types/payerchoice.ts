/**
 * Who pays an order.
 *
 * @module types/payerchoice
 */

/** Who pays an order. */
export enum PayerChoice {
  /** The account owner pays. */
  Self = 'self',
  /** Another person pays. */
  Other = 'other'
}
