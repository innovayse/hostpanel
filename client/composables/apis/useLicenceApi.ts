/**
 * Endpoints of a licence service under `/api/portal/client/services/{id}/licence`: reading the licence and
 * binding it to another address.
 *
 * The file lists what the backend offers and nothing else: no state, no caching, no error handling. The
 * licence key is never returned by the backend, so there is nothing here that reads or sends one.
 *
 * @module composables/apis/useLicenceApi
 */

import { apiFetch } from '~/composables/useApi'
import { HttpMethod } from '~/types/httpmethod'
import type { ServiceLicence } from '~/types/servicelicence'

/**
 * The licence surface, one function per endpoint.
 *
 * @returns The licence endpoint functions.
 */
export const useLicenceApi = () => {
  /**
   * Reads the licence of a service.
   *
   * @param id - Service id.
   * @returns The licence.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const fetchLicence = (id: string): Promise<ServiceLicence> =>
    apiFetch<ServiceLicence>(`/api/portal/client/services/${id}/licence`)

  /**
   * Binds the licence of a service to another IP address or host name.
   *
   * @param id - Service id.
   * @param binding - The new IP address or host name.
   * @returns The licence as it is after the change.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const rebindLicence = (id: string, binding: string): Promise<ServiceLicence> =>
    apiFetch<ServiceLicence>(`/api/portal/client/services/${id}/licence/rebind`, { method: HttpMethod.Post, body: { binding } })

  return { fetchLicence, rebindLicence }
}
