/**
 * The payer of an invoice, as `GET /api/me/invoices/{id}/payer` answers.
 *
 * @module types/invoicepayer
 */

import type { ContactPerson } from '~/types/contactperson'

/** The payer of an invoice. */
export interface InvoicePayer {
  /** The order the invoice bills; null when it has none, and then there is no payer to record. */
  orderId: number | null
  /** The order's number; null when the invoice has no order. */
  orderNumber: string | null
  /** The recorded payer; null when none was recorded. */
  payer: ContactPerson | null
}
