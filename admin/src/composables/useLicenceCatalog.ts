/**
 * The vendor products of the licence reseller account a product's server group stands on.
 */
import { computed, ref, watch } from 'vue'
import type { ComputedRef, Ref } from 'vue'
import { platformServerOf } from '@/lib/servers'
import { useServersStore } from '@/stores/servers'
import type { LicenceProductDto } from '@/types/licence'
import type { ServerDto } from '@/types/server'

/** What {@link useLicenceCatalog} gives the screen. */
export interface LicenceCatalog {
  /** True while the vendor is being asked. */
  loading: Ref<boolean>
  /** True once the vendor answered its products, so the screen offers them instead of a typed product id. */
  available: ComputedRef<boolean>
  /** The products the vendor sells; empty until loaded or when the group is no licence reseller group. */
  products: Ref<LicenceProductDto[]>
}

/**
 * Reads the products of the licence reseller account behind a group's servers whenever the servers change. A group with no plugin
 * server, a server no licence plugin serves (`SERVER_NOT_LICENCE`) and a refused or failed read all leave the catalog unavailable,
 * so the screen keeps its typed product id and a product made before the list existed keeps working.
 *
 * @param servers - The servers of the chosen server group; empty when none is chosen.
 * @returns Whether the catalog is available, and its products.
 */
export const useLicenceCatalog = (servers: Ref<readonly ServerDto[]>): LicenceCatalog => {
  /** Servers store: owns the request and the module options that tell a plugin server apart. */
  const store = useServersStore()

  /** True while the vendor is being asked. */
  const loading = ref(false)

  /** The vendor's products. */
  const products = ref<LicenceProductDto[]>([])

  /** Whether the vendor answered. */
  const loaded = ref(false)

  /** The server asked, null when the group has no plugin server. */
  const platformServerId = computed<number | null>(() => platformServerOf(servers.value, store.moduleOptions))

  /** The latest request, so a slower answer for a group the operator already left is dropped. */
  let latest = 0

  /**
   * Reads the products of the licence server, or clears them when there is none.
   *
   * @param serverId - The server to ask, or null.
   * @returns Resolves when the answer is in.
   */
  const load = async (serverId: number | null): Promise<void> => {
    const request = ++latest
    products.value = []
    loaded.value = false
    if (serverId === null) {
      loading.value = false
      return
    }
    loading.value = true
    const listed = await store.fetchLicenceProducts(serverId)
    if (request !== latest) {
      return
    }
    loading.value = false
    if (listed !== null) {
      products.value = listed
      loaded.value = true
    }
  }

  watch(platformServerId, (serverId) => load(serverId), { immediate: true })

  return { loading, available: computed(() => loaded.value), products }
}
