/**
 * What an order for a product must carry beyond the product and its billing cycle, as its platform asks for it.
 *
 * @module types/productrequirements
 */

/** What an order for a product must carry; answered by `GET /api/portal/public/products/:id/order-requirements`. */
export interface ProductOrderRequirements {
  /** Whether the product's platform creates a server only with an SSH public key, so the order must carry one. */
  sshKeyRequired: boolean
}
