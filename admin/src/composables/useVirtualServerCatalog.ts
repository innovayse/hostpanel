/**
 * The plans, images and locations of the virtual server platform a product's server group stands on.
 */
import { computed, ref, watch } from 'vue'
import type { ComputedRef, Ref } from 'vue'
import { platformServerOf } from '@/lib/servers'
import { useServersStore } from '@/stores/servers'
import type { ServerDto, VirtualServerImageDto, VirtualServerLocationDto, VirtualServerPlanDto } from '@/types/server'

/** What {@link useVirtualServerCatalog} gives the screen. */
export interface VirtualServerCatalog {
  /** True while the platform is being asked. */
  loading: Ref<boolean>
  /** True once the platform answered its plans and images, so the screen offers them instead of a typed package name. */
  available: ComputedRef<boolean>
  /** The plans the platform offers; empty until loaded or when it is no virtual server platform. */
  plans: Ref<VirtualServerPlanDto[]>
  /** The images the platform offers; empty until loaded or when it is no virtual server platform. */
  images: Ref<VirtualServerImageDto[]>
  /**
   * The locations the platform can create a server in; empty until loaded, when it is no virtual server platform, or when its
   * plugin lists none (the platform then places the server itself).
   */
  locations: Ref<VirtualServerLocationDto[]>
}

/**
 * Reads the plans and images of the platform behind a group's servers whenever the servers change. A group with no plugin server, a
 * server no virtual server plugin serves (`SERVER_NOT_VIRTUAL_SERVER`) and a refused or failed read all leave the catalog
 * unavailable, so the screen keeps its typed package name and a product made before plans were chosen keeps working. The locations
 * are read once the plans and images are in; a platform that lists none leaves them empty without making the catalog unavailable.
 *
 * @param servers - The servers of the chosen server group; empty when none is chosen.
 * @returns Whether the catalog is available, and its plans and images.
 */
export const useVirtualServerCatalog = (servers: Ref<readonly ServerDto[]>): VirtualServerCatalog => {
  /** Servers store: owns the request and the module options that tell a plugin server apart. */
  const store = useServersStore()

  /** True while the platform is being asked. */
  const loading = ref(false)

  /** The platform's plans. */
  const plans = ref<VirtualServerPlanDto[]>([])

  /** The platform's images. */
  const images = ref<VirtualServerImageDto[]>([])

  /** The platform's locations. */
  const locations = ref<VirtualServerLocationDto[]>([])

  /** Whether the platform answered. */
  const loaded = ref(false)

  /** The server asked, null when the group has no plugin server. */
  const platformServerId = computed<number | null>(() => platformServerOf(servers.value, store.moduleOptions))

  /** The latest request, so a slower answer for a group the operator already left is dropped. */
  let latest = 0

  /**
   * Reads the catalog of the platform server, or clears it when there is none.
   *
   * @param serverId - The server to ask, or null.
   * @returns Resolves when the answer is in.
   */
  const load = async (serverId: number | null): Promise<void> => {
    const request = ++latest
    plans.value = []
    images.value = []
    locations.value = []
    loaded.value = false
    if (serverId === null) {
      loading.value = false
      return
    }
    loading.value = true
    const catalog = await store.fetchVirtualServerCatalog(serverId)
    if (request !== latest) {
      return
    }
    if (catalog === null) {
      loading.value = false
      return
    }
    const listed = await store.fetchVirtualServerLocations(serverId)
    if (request !== latest) {
      return
    }
    loading.value = false
    plans.value = catalog.plans
    images.value = catalog.images
    locations.value = listed ?? []
    loaded.value = true
  }

  watch(platformServerId, (serverId) => load(serverId), { immediate: true })

  return { loading, available: computed(() => loaded.value), plans, images, locations }
}
