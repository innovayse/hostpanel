/**
 * Why a hosted-gateway payment was not taken, as the backend reports it.
 *
 * The list is the same for every payment gateway: the payment plugin maps its gateway's own codes
 * to it, so the page only ever shows a sentence of its own for the value, never the gateway's text.
 * The values are the backend's enum names.
 *
 * @module types/gatewayfailurereason
 */

/** The gateway-neutral reason a payment attempt failed. */
export enum GatewayFailureReason {
  /** Declined for a reason the gateway did not specify. */
  Declined = 'Declined',
  /** Too little funds or credit. */
  InsufficientFunds = 'InsufficientFunds',
  /** The card or payment method has expired. */
  ExpiredPaymentMethod = 'ExpiredPaymentMethod',
  /** The payment details were rejected as incorrect. */
  InvalidPaymentDetails = 'InvalidPaymentDetails',
  /** The issuer's authentication step was not completed or failed. */
  AuthenticationFailed = 'AuthenticationFailed',
  /** Blocked by a fraud or risk check. */
  FraudSuspected = 'FraudSuspected',
  /** A spending, frequency or amount limit was reached. */
  LimitExceeded = 'LimitExceeded',
  /** The payment method, card type or currency is not supported. */
  PaymentMethodNotSupported = 'PaymentMethodNotSupported',
  /** The payment method is blocked, lost, stolen or closed. */
  PaymentMethodBlocked = 'PaymentMethodBlocked',
  /** A technical error at the gateway or the issuer. */
  ProcessingError = 'ProcessingError'
}

/** Every known reason, to tell a value the page has a sentence for from anything else. */
const KNOWN_REASONS: ReadonlySet<string> = new Set(Object.values(GatewayFailureReason))

/**
 * Narrows a value from the backend to a known reason.
 *
 * @param value - What the backend answered.
 * @returns The reason, or `undefined` for anything the page has no sentence for.
 */
export const asGatewayFailureReason = (value: unknown): GatewayFailureReason | undefined =>
  typeof value === 'string' && KNOWN_REASONS.has(value) ? (value as GatewayFailureReason) : undefined
