/**
 * GET /api/portal/public/products/:id/order-requirements
 *
 * Returns what an order for the product must carry beyond the product and its billing cycle: whether its platform creates a
 * server only with an SSH public key, so the order screen asks for one. The backend refuses an unknown product with its own
 * code, which passes through with its sentence.
 *
 * Not cached: the platform behind a product can change, and an order without a key it now needs is refused.
 *
 * @module server/api/portal/public/products/[id]/order-requirements.get
 */
import type { ProductOrderRequirements } from '~/types/productrequirements'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<ProductOrderRequirements>(event, `/public/products/${id}/order-requirements`)
})
