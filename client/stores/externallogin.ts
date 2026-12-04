/**
 * External sign-in: the providers the operator offers, the logins linked to the signed-in account,
 * and the actions that start a sign-in, start a link or unlink.
 *
 * The providers list is read for an anonymous visitor on the sign-in page; a failed read leaves it
 * empty, so the feature is simply not offered. Every refusal of an action is kept as the API's own
 * sentence. URLs and transport belong to {@link useExternalLoginApi}.
 *
 * @module stores/externallogin
 */

import { defineStore } from 'pinia'
import { useExternalLoginApi } from '~/composables/apis/useExternalLoginApi'
import { apiErrorMessage } from '~/lib/errorHandler'
import { ActionOutcome } from '~/types/actionoutcome'
import type { ExternalLogin } from '~/types/externallogin'
import type { ExternalProvider } from '~/types/externalprovider'
import { isSafeRedirectUrl } from '~/utils/externalRedirect'
import { translate } from '~/utils/translate'

/**
 * Store for the external sign-in providers and the account's linked logins.
 *
 * @returns The state and the actions that change it.
 */
export const useExternalLoginStore = defineStore('externalLogin', () => {
  const api = useExternalLoginApi()

  /** The providers the operator offers; empty until read, and when the read failed. */
  const providers = ref<ExternalProvider[]>([])

  /** The external logins linked to the signed-in account. */
  const logins = ref<ExternalLogin[]>([])

  /** Whether the signed-in account has a password of its own. */
  const hasPassword = ref(true)

  /** Whether a provider or login read is in flight. */
  const loading = ref(false)

  /** Key of the provider whose start, link or unlink is in flight; empty when none. */
  const busyKey = ref('')

  /** The sentence for the last refused action; empty when there is none. */
  const error = ref('')

  /**
   * Whether the last linked login is the only way to sign in, so unlinking it would lock the
   * account out. The API refuses it too; this only explains the disabled button.
   */
  const isLastMethod = computed<boolean>(() => !hasPassword.value && logins.value.length === 1)

  /** Providers not yet linked to the account. */
  const unlinkedProviders = computed<ExternalProvider[]>(() =>
    providers.value.filter(provider => !logins.value.some(login => login.providerKey === provider.providerKey))
  )

  /**
   * Reads the offered providers. A failure hides the feature silently.
   *
   * @returns Resolves when settled.
   */
  const loadProviders = async (): Promise<void> => {
    try {
      providers.value = await api.fetchProviders()
    } catch {
      providers.value = []
    }
  }

  /**
   * Reads the signed-in account's linked logins. A failure leaves them empty and shows no error:
   * the card is optional.
   *
   * @returns Resolves when settled.
   */
  const loadLogins = async (): Promise<void> => {
    loading.value = true
    try {
      const list = await api.fetchLogins()
      logins.value = Array.isArray(list.logins) ? list.logins : []
      hasPassword.value = list.hasPassword
    } catch {
      logins.value = []
      hasPassword.value = true
    } finally {
      loading.value = false
    }
  }

  /**
   * Sends the browser to the provider's authorization page, when it is a safe address.
   *
   * @param authorizationUrl - The address the API returned.
   * @returns True when the browser was handed over.
   */
  const follow = (authorizationUrl: string): boolean => {
    if (!isSafeRedirectUrl(authorizationUrl)) {
      error.value = translate('client.externalLogin.errors.EXTERNAL_SIGN_IN_UNAUTHORIZED')
      return false
    }
    window.location.assign(authorizationUrl)
    return true
  }

  /**
   * Starts a sign-in or a link and follows the provider's address.
   *
   * @param providerKey - Key of the provider.
   * @param returnPath - Local path to come back to, or null for the default.
   * @param linking - True to link to the signed-in account, false to sign in.
   * @returns Whether the browser left for the provider; on false {@link error} holds the sentence.
   */
  const begin = async (providerKey: string, returnPath: string | null, linking: boolean): Promise<boolean> => {
    error.value = ''
    busyKey.value = providerKey
    try {
      const started = linking
        ? await api.link(providerKey, returnPath)
        : await api.start(providerKey, returnPath)
      return follow(started.authorizationUrl)
    } catch (e: unknown) {
      error.value = apiErrorMessage(e)
      return false
    } finally {
      busyKey.value = ''
    }
  }

  /**
   * Starts a sign-in with a provider.
   *
   * @param providerKey - Key of the provider.
   * @param returnPath - Local path to come back to after signing in, or null for the default.
   * @returns Whether the browser left for the provider.
   */
  const signIn = (providerKey: string, returnPath: string | null = null): Promise<boolean> =>
    begin(providerKey, returnPath, false)

  /**
   * Starts linking a provider to the signed-in account.
   *
   * @param providerKey - Key of the provider.
   * @param returnPath - Local path to come back to after linking.
   * @returns Whether the browser left for the provider.
   */
  const link = (providerKey: string, returnPath: string | null): Promise<boolean> =>
    begin(providerKey, returnPath, true)

  /**
   * Unlinks a login and drops it from the list once the API confirmed.
   *
   * @param providerKey - Key of the provider to unlink.
   * @returns How it ended; on `Failed`, {@link error} holds the sentence.
   */
  const unlink = async (providerKey: string): Promise<ActionOutcome> => {
    error.value = ''
    busyKey.value = providerKey
    try {
      await api.unlink(providerKey)
      logins.value = logins.value.filter(login => login.providerKey !== providerKey)
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      error.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      busyKey.value = ''
    }
  }

  return {
    providers,
    logins,
    hasPassword,
    loading,
    busyKey,
    error,
    isLastMethod,
    unlinkedProviders,
    loadProviders,
    loadLogins,
    signIn,
    link,
    unlink
  }
})
