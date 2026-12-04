/**
 * Where a service's free trial stands, as the backend's `TrialStatus` names it.
 */

/** State of a service's free trial. */
export const TrialStatus = {
  /** The trial is running. */
  Active: 'Active',
  /** The trial ended and its first invoice is waiting for payment. */
  AwaitingPayment: 'AwaitingPayment',
  /** The conversion invoice was paid; the service is an ordinary paid one. */
  ConvertedToPaid: 'ConvertedToPaid',
  /** The trial was ended without becoming a paid service. */
  Terminated: 'Terminated',
} as const

/** One of the {@link TrialStatus} values. */
export type TrialStatus = (typeof TrialStatus)[keyof typeof TrialStatus]
