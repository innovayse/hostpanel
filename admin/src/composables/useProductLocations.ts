/**
 * The locations a virtual server product allows, named as its platform names them, whatever the product's status and however
 * many it allows (a fixed location included), so staff read every stored location by name.
 *
 * Several screens need it: the import of an existing service picks one, the service and order detail screens show the
 * name of the one a service or order line carries.
 */

import { ref, watch } from 'vue'
import type { Ref } from 'vue'
import { useProductsApi } from '@/composables/apis/useProductsApi'
import type { VirtualServerLocationDto } from '@/types/server'

/** What {@link useProductLocations} hands back. */
export interface ProductLocations {
  /** The locations the product allows, named; empty when it allows none or they could not be read. */
  locations: Ref<VirtualServerLocationDto[]>
  /** Whether the locations could not be read (the platform or the product refused). */
  failed: Ref<boolean>
  /**
   * The display name of a location: the name the catalogue gives it, else the id itself.
   *
   * @param locationId The location id, as stored on a service or order line.
   * @returns The name, or the id when the catalogue does not list it.
   */
  nameOf: (locationId: string) => string
}

/**
 * Reads the locations of the product the given ref names, again whenever it changes. A product of null clears them.
 *
 * @param productId The product, or null for none.
 * @returns The reactive locations, the failure flag and the name lookup.
 */
export const useProductLocations = (productId: Ref<number | null>): ProductLocations => {
  const { listProductLocations } = useProductsApi()
  const locations = ref<VirtualServerLocationDto[]>([])
  const failed = ref(false)

  /** Ignores the answer of a read a newer product choice has overtaken. */
  let generation = 0

  watch(productId, async (id) => {
    const current = ++generation
    locations.value = []
    failed.value = false
    if (id === null) {
      return
    }
    try {
      const listed = await listProductLocations(id)
      if (current === generation) {
        locations.value = listed
      }
    } catch {
      if (current === generation) {
        failed.value = true
      }
    }
  }, { immediate: true })

  /**
   * Names a location.
   *
   * @param locationId - The location's id.
   * @returns The location's name, or the id itself when the list does not carry it.
   */
  const nameOf = (locationId: string): string =>
    locations.value.find(location => location.id === locationId)?.name ?? locationId

  return { locations, failed, nameOf }
}
