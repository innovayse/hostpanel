/**
 * Endpoints for signing in with an external identity provider, under `/api/portal/auth/external`
 * and `/api/portal/auth/external-logins`.
 *
 * Stateless by contract: no `ref`, no `computed`, no caching; the store owns the state.
 *
 * @module composables/apis/useExternalLoginApi
 */

import { apiFetch } from '~/composables/useApi'
import { HttpMethod } from '~/types/httpmethod'
import type { ExternalAuthStart } from '~/types/externalauthstart'
import type { ExternalLoginList } from '~/types/externalloginlist'
import type { ExternalProvider } from '~/types/externalprovider'

/** Base path of the provider endpoints. */
const EXTERNAL = '/api/portal/auth/external'

/** Path of the linked-login endpoints. */
const LOGINS = '/api/portal/auth/external-logins'

/**
 * The external sign-in surface, one function per endpoint.
 *
 * @returns The endpoint functions.
 */
export const useExternalLoginApi = () => {
  /**
   * Lists the providers the operator offers.
   *
   * @returns The providers; an empty list when the answer is not a list.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchProviders = async (): Promise<ExternalProvider[]> => {
    const list = await apiFetch<ExternalProvider[]>(`${EXTERNAL}/providers`)
    return Array.isArray(list) ? list : []
  }

  /**
   * Starts a sign-in with a provider.
   *
   * @param providerKey - Key of the provider.
   * @param returnPath - Local path to come back to, or null for the default.
   * @returns Where the browser goes to authenticate.
   * @throws Whatever `apiFetch` throws.
   */
  const start = (providerKey: string, returnPath: string | null): Promise<ExternalAuthStart> =>
    apiFetch<ExternalAuthStart>(`${EXTERNAL}/${encodeURIComponent(providerKey)}/start`, {
      method: HttpMethod.Post,
      body: { returnPath }
    })

  /**
   * Starts linking a provider to the signed-in account.
   *
   * @param providerKey - Key of the provider.
   * @param returnPath - Local path to come back to, or null for the default.
   * @returns Where the browser goes to authenticate.
   * @throws Whatever `apiFetch` throws.
   */
  const link = (providerKey: string, returnPath: string | null): Promise<ExternalAuthStart> =>
    apiFetch<ExternalAuthStart>(`${EXTERNAL}/${encodeURIComponent(providerKey)}/link`, {
      method: HttpMethod.Post,
      body: { returnPath }
    })

  /**
   * Reads how the signed-in account can sign in.
   *
   * @returns Whether it has a password and which external logins are linked.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchLogins = (): Promise<ExternalLoginList> =>
    apiFetch<ExternalLoginList>(LOGINS)

  /**
   * Unlinks an external login from the signed-in account.
   *
   * @param providerKey - Key of the provider to unlink.
   * @returns The key of the provider that was unlinked.
   * @throws Whatever `apiFetch` throws: the last remaining way to sign in is refused.
   */
  const unlink = (providerKey: string): Promise<{ providerKey: string }> =>
    apiFetch<{ providerKey: string }>(`${LOGINS}/${encodeURIComponent(providerKey)}`, {
      method: HttpMethod.Delete
    })

  return { fetchProviders, start, link, fetchLogins, unlink }
}
