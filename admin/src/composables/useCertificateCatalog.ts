/**
 * The authority products of the certificate authority account the operator chose for a certificate product.
 */
import { computed, ref, watch } from 'vue'
import type { ComputedRef, Ref } from 'vue'
import { useServersStore } from '@/stores/servers'
import type { CertificateProductDto } from '@/types/certificate'

/** What {@link useCertificateCatalog} gives the screen. */
export interface CertificateCatalog {
  /** True while the authority is being asked. */
  loading: Ref<boolean>
  /** True once the authority answered its products, so the screen offers them instead of a typed product id. */
  available: ComputedRef<boolean>
  /** The products the authority sells; empty until loaded or when the group is no certificate group. */
  products: Ref<CertificateProductDto[]>
}

/**
 * Reads the products of the chosen certificate authority account whenever the choice changes. No account chosen, a server no
 * certificate plugin serves (`SERVER_NOT_CERTIFICATE`) and a refused or failed read all leave the catalog unavailable, so the
 * screen keeps its typed product id. Nothing is picked automatically: only the account the operator chose is asked.
 *
 * @param serverId - The chosen authority account; null while none is chosen.
 * @returns Whether the catalog is available, and its products.
 */
export const useCertificateCatalog = (serverId: Ref<number | null>): CertificateCatalog => {
  /** Servers store: owns the request. */
  const store = useServersStore()

  /** True while the authority is being asked. */
  const loading = ref(false)

  /** The authority's products. */
  const products = ref<CertificateProductDto[]>([])

  /** Whether the authority answered. */
  const loaded = ref(false)

  /** The latest request, so a slower answer for an account the operator already left is dropped. */
  let latest = 0

  /**
   * Reads the products of the certificate server, or clears them when there is none.
   *
   * @param id - The server to ask, or null.
   * @returns Resolves when the answer is in.
   */
  const load = async (id: number | null): Promise<void> => {
    const request = ++latest
    products.value = []
    loaded.value = false
    if (id === null) {
      loading.value = false
      return
    }
    loading.value = true
    const listed = await store.fetchCertificateProducts(id)
    if (request !== latest) {
      return
    }
    loading.value = false
    if (listed !== null) {
      products.value = listed
      loaded.value = true
    }
  }

  watch(serverId, load, { immediate: true })

  return { loading, available: computed(() => loaded.value), products }
}
