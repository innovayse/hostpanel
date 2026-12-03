/**
 * A refund the payment gateway accepted but has not paid out yet, as `MyPendingRefundDto` sends it on the
 * client's own invoice. The gateway, its references and staff notes are not part of the client's view.
 *
 * @module types/clientpendingrefund
 */

/** Where a pending refund stands, member names verbatim as the API sends them. */
export enum ClientPendingRefundStatus {
  /** The gateway accepted the refund and has not paid it out. */
  Pending = 'Pending'
}

/** One refund still waiting for the gateway, as `MyPendingRefundDto` sends it. */
export interface ClientPendingRefund {
  /** The amount being refunded, in {@link ClientPendingRefund.currency}. */
  amount: number
  /** ISO 4217 code of the invoice. */
  currency: string
  /** Where the refund stands. */
  status: ClientPendingRefundStatus
  /** When the refund was started (UTC, ISO 8601). */
  createdAt: string
  /** The link the client opens to receive the refund; null when there is none. Shown only when it is `https://`. */
  claimUrl: string | null
}
