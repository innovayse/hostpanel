/**
 * Starting a free trial: the one request, whether it is in flight and why the last one was refused.
 *
 * @module stores/trialstart
 */

import { defineStore } from 'pinia'
import { ref } from 'vue'
import { useClientApi } from '~/composables/apis/useClientApi'
import { apiErrorCode, apiErrorMessage, PortalErrorCode } from '~/lib/errorHandler'
import { useClientStore } from '~/stores/client'
import type { TrialStartRequest } from '~/types/trialstartrequest'

/** State of the free-trial start. */
export const useTrialStartStore = defineStore('trialstart', () => {
  /** The client API. */
  const api = useClientApi()

  /** Whether a start request is in flight. */
  const starting = ref(false)

  /** The API's sentence for the last refused start; empty when none. */
  const error = ref('')

  /** Whether the last start was refused because the email address is not confirmed. */
  const needsVerifiedEmail = ref(false)

  /** Forgets the last refusal. */
  const reset = (): void => {
    error.value = ''
    needsVerifiedEmail.value = false
  }

  /**
   * Starts a free trial. A call made while one is in flight does nothing.
   *
   * @param body - The product and the choices it asks for.
   * @returns The id of the new service, or null when nothing was started (see {@link error}).
   */
  const start = async (body: TrialStartRequest): Promise<number | null> => {
    if (starting.value) {
      return null
    }
    reset()
    starting.value = true
    try {
      const id = await api.startTrial(body)
      await useClientStore().fetchServices(true)
      return id
    } catch (e: unknown) {
      error.value = apiErrorMessage(e)
      needsVerifiedEmail.value = apiErrorCode(e) === PortalErrorCode.TrialEmailNotVerified
      return null
    } finally {
      starting.value = false
    }
  }

  return { starting, error, needsVerifiedEmail, reset, start }
})
