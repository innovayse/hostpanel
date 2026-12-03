/**
 * Endpoints of a certificate service under `/api/portal/client/services/{id}/certificate`: reading the
 * certificate, ordering it, reissuing it and downloading the issued files.
 *
 * The file lists what the backend offers and nothing else: no state, no caching, no error handling. Only a CSR is
 * ever sent; the backend never sees or returns a private key.
 *
 * @module composables/apis/useCertificateApi
 */

import { apiFetch } from '~/composables/useApi'
import { HttpMethod } from '~/types/httpmethod'
import type { CertificateDownload, CertificateOrder, CertificateRequest, ServiceCertificate } from '~/types/servicecertificate'

/**
 * The certificate surface, one function per endpoint.
 *
 * @returns The certificate endpoint functions.
 */
export const useCertificateApi = () => {
  /**
   * Reads the certificate of a service.
   *
   * @param id - Service id.
   * @returns The certificate.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const fetchCertificate = (id: string): Promise<ServiceCertificate> =>
    apiFetch<ServiceCertificate>(`/api/portal/client/services/${id}/certificate`)

  /**
   * Orders the certificate of a service that waits for its configuration.
   *
   * @param id - Service id.
   * @param order - The CSR, the names, the proof of control and, where the product asks, the organisation.
   * @returns The certificate as it is after the order.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const orderCertificate = (id: string, order: CertificateOrder): Promise<ServiceCertificate> =>
    apiFetch<ServiceCertificate>(`/api/portal/client/services/${id}/certificate`, { method: HttpMethod.Post, body: order })

  /**
   * Reissues an issued certificate with a new CSR.
   *
   * @param id - Service id.
   * @param request - The new CSR, the names and the proof of control.
   * @returns The certificate as it is after the request.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const reissueCertificate = (id: string, request: CertificateRequest): Promise<ServiceCertificate> =>
    apiFetch<ServiceCertificate>(`/api/portal/client/services/${id}/certificate/reissue`, { method: HttpMethod.Post, body: request })

  /**
   * Reads the issued certificate and its chain.
   *
   * @param id - Service id.
   * @returns The PEM files and their validity.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const downloadCertificate = (id: string): Promise<CertificateDownload> =>
    apiFetch<CertificateDownload>(`/api/portal/client/services/${id}/certificate/download`)

  return { fetchCertificate, orderCertificate, reissueCertificate, downloadCertificate }
}
