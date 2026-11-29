/**
 * One line item on an invoice, as `InvoiceItemDto` sends it.
 *
 * @module types/clientinvoiceitem
 */

/** One line item on an invoice, as `InvoiceItemDto` sends it. */
export interface ClientInvoiceItem {
  /** Line item primary key. */
  id: number
  /** Human-readable charge description. */
  description: string
  /** Price per unit. */
  unitPrice: number
  /** Number of units. */
  quantity: number
  /** Line total (`unitPrice` × `quantity`). */
  amount: number
  /** Tax rate in percent the line was taxed at; `0` when the invoice carries no tax. */
  taxRate: number
  /** Tax on the line, in the invoice currency; the lines' tax adds up to the invoice's tax. */
  taxAmount: number
  /**
   * Client group discount in percent already taken off the list price to reach `unitPrice`;
   * `0` for a line without one.
   */
  discountPercent: number
  /** SKU of the product the line was sold from, from its product snapshot; `null` for a line without one (a domain, a manual line). */
  sku: string | null
}
