/**
 * The client's view of the licence behind one of their services: the licence as the backend reports it, and the
 * change of the address it is bound to.
 *
 * State lives in the calling component's scope, not in a store. A refusal is kept as the API's own sentence, so the
 * codes of the licence area (`LICENCE_BINDING_INVALID`, `PANEL_ADDRESS_INVALID`, `PANEL_ADDRESS_TAKEN`,
 * `SERVICE_LICENCE_UPSTREAM_FAILED`, `SERVICE_NOT_LICENCE`) need no mapping here: the backend writes each sentence in
 * the reader's language. The licence key never passes through here; the backend does not return it.
 *
 * Call it from `setup`; it registers its own cleanup with the current effect scope.
 *
 * @module composables/useMyLicence
 */

import { onScopeDispose, ref } from 'vue'
import { useLicenceApi } from '~/composables/apis/useLicenceApi'
import { apiErrorMessage } from '~/lib/errorHandler'
import { ActionOutcome } from '~/types/actionoutcome'
import type { ServiceLicence } from '~/types/servicelicence'

/**
 * Controls of the licence of one service.
 *
 * @param serviceId - The id of the service whose licence is shown.
 * @returns Reactive licence, error sentence and in-flight flags, and the functions that read and change it.
 */
export const useMyLicence = (serviceId: string) => {
  /** The licence endpoints. */
  const api = useLicenceApi()

  /** The licence as last read; null until read, or when it could not be read. */
  const licence = ref<ServiceLicence | null>(null)

  /** The API's sentence when the licence could not be read; empty when there is none to show. */
  const loadError = ref('')

  /** The API's sentence when the address could not be changed; empty when there is none to show. */
  const rebindError = ref('')

  /** Whether the licence is being read. */
  const loading = ref(false)

  /** Whether the address is being changed. */
  const rebinding = ref(false)

  /** Whether the owning scope has ended, so a late answer is dropped instead of kept. */
  let disposed = false

  /**
   * Reads the licence. A refusal lands in {@link loadError}.
   *
   * @returns Resolves when the read has ended.
   */
  const load = async (): Promise<void> => {
    loading.value = true
    loadError.value = ''
    try {
      const read = await api.fetchLicence(serviceId)
      licence.value = disposed ? null : read
    } catch (e: unknown) {
      loadError.value = apiErrorMessage(e)
    } finally {
      loading.value = false
    }
  }

  /**
   * Binds the licence to another IP address or host name. A refusal lands in {@link rebindError}.
   *
   * @param binding - The new address, as typed; surrounding blanks are dropped.
   * @returns How the attempt ended; a call while another change runs is not started and counts as failed.
   */
  const rebind = async (binding: string): Promise<ActionOutcome> => {
    if (rebinding.value) {
      return ActionOutcome.Failed
    }
    rebinding.value = true
    rebindError.value = ''
    try {
      const changed = await api.rebindLicence(serviceId, binding.trim())
      licence.value = disposed ? null : changed
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      rebindError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      rebinding.value = false
    }
  }

  onScopeDispose(() => {
    disposed = true
  })

  return { licence, loadError, rebindError, loading, rebinding, load, rebind }
}
