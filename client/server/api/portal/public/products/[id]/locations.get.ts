/**
 * GET /api/portal/public/products/:id/locations
 *
 * Returns the locations a client may choose when ordering a virtual server product: the product's allowed set as its platform
 * still offers it. Empty when the product does not let the client choose (no location, or one fixed by staff). The backend
 * refuses an unknown or inactive product with its own code, which passes through with its sentence.
 *
 * Not cached: the platform's list can change, and an order with a location it no longer offers is refused.
 *
 * @module server/api/portal/public/products/[id]/locations.get
 */
import type { ProductLocation } from '~/types/productlocation'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<ProductLocation[]>(event, `/public/products/${id}/locations`)
})
