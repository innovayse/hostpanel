/**
 * Endpoints of products that no store owns: the defaults of the free-trial settings and the named locations a product allows.
 *
 * No state lives here; every function rejects with an `ApiError` carrying the problem+json body.
 */

import { useApi } from '@/composables/useApi'
import { ApiPath } from '@/lib/apiPaths'
import type { ProductTrialDefaults } from '@/types/product'
import type { VirtualServerLocationDto } from '@/types/server'

/**
 * Endpoint functions for `/products`.
 *
 * @returns One typed function per endpoint.
 */
export const useProductsApi = () => {
  const { request } = useApi()

  /**
   * Reads the defaults and limits of the free-trial settings.
   *
   * @returns The defaults a new product starts with and the ranges the API accepts.
   */
  const getTrialDefaults = (): Promise<ProductTrialDefaults> =>
    request<ProductTrialDefaults>(`${ApiPath.Products}/trial-defaults`)

  /**
   * Names every location a virtual server product allows, whatever its status and however many it allows (staff view). A
   * location its platform no longer lists is named by its id. Empty when the product allows none.
   *
   * @param productId The product.
   * @returns The allowed locations, in the product's order.
   */
  const listProductLocations = (productId: number): Promise<VirtualServerLocationDto[]> =>
    request<VirtualServerLocationDto[]>(`${ApiPath.Products}/${productId}/locations`)

  return { getTrialDefaults, listProductLocations }
}
