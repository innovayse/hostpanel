/**
 * The readable name of a gateway id payments are stored under.
 *
 * @module types/paymentmethodname
 */

/** One gateway id and the name the server gave it, from `GET /api/portal/client/payment-method-names`. */
export interface PaymentMethodName {
  /** The gateway id as it is stored. */
  method: string
  /** The name to show for it. */
  name: string
}
