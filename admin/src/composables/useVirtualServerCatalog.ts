/**
 * The plans and images of the virtual server platform a product's server group stands on.
 */
import { computed, ref, watch } from 'vue'
import type { ComputedRef, Ref } from 'vue'
import { platformServerOf } from '@/lib/servers'
import { useServersStore } from '@/stores/servers'
import type { ServerDto, VirtualServerImageDto, VirtualServerPlanDto } from '@/types/server'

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
}

/**
 * Reads the plans and images of the platform behind a group's servers whenever the servers change. A group with no plugin server, a
 * server no virtual server plugin serves (`SERVER_NOT_VIRTUAL_SERVER`) and a refused or failed read all leave the catalog
 * unavailable, so the screen keeps its typed package name and a product made before plans were chosen keeps working.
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
    loading.value = false
    if (catalog !== null) {
      plans.value = catalog.plans
      images.value = catalog.images
      loaded.value = true
    }
  }

  watch(platformServerId, (serverId) => load(serverId), { immediate: true })

  return { loading, available: computed(() => loaded.value), plans, images }
}
