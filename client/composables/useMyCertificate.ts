/**
 * The client's view of the TLS certificate behind one of their services: the certificate as the backend reports
 * it, its order, its reissue and the download of the issued files.
 *
 * State lives in the calling component's scope, not in a store. A refusal is kept as the API's own sentence, so the
 * codes of the certificate area (`CERTIFICATE_CSR_INVALID`, `CERTIFICATE_PRIVATE_KEY_REFUSED`,
 * `CERTIFICATE_ORDER_STATE_INVALID`, `SERVICE_CERTIFICATE_UPSTREAM_FAILED` and the rest) need no mapping here: the
 * backend writes each sentence in the reader's language. The one code that is read is `SERVICE_NOT_CERTIFICATE`,
 * which means the service has no certificate and the panel is not to be shown. A private key never passes through
 * here: only a CSR is sent.
 *
 * Call it from `setup`; it registers its own cleanup with the current effect scope.
 *
 * @module composables/useMyCertificate
 */

import { onScopeDispose, ref } from 'vue'
import { useCertificateApi } from '~/composables/apis/useCertificateApi'
import { apiErrorCode, apiErrorMessage } from '~/lib/errorHandler'
import { ActionOutcome } from '~/types/actionoutcome'
import type { CertificateOrder, CertificateRequest, ServiceCertificate } from '~/types/servicecertificate'
import { CERTIFICATE_FILE_NAMES, CertificateFile, fullChainPem } from '~/utils/certificate'
import { saveBlob } from '~/utils/saveBlob'

/** The code the backend answers when the service is not a certificate. */
const NOT_CERTIFICATE_CODE = 'SERVICE_NOT_CERTIFICATE'

/** Media type of the saved PEM files. */
const PEM_MEDIA_TYPE = 'application/x-pem-file'

/**
 * Controls of the certificate of one service.
 *
 * @param serviceId - The id of the service whose certificate is shown.
 * @returns Reactive certificate, error sentences and in-flight flags, and the functions that read and change it.
 */
export const useMyCertificate = (serviceId: string) => {
  /** The certificate endpoints. */
  const api = useCertificateApi()

  /** The certificate as last read; null until read, or when it could not be read. */
  const certificate = ref<ServiceCertificate | null>(null)

  /** Whether the backend said the service is not a certificate, so the panel is not shown. */
  const notCertificate = ref(false)

  /** The API's sentence when the certificate could not be read; empty when there is none to show. */
  const loadError = ref('')

  /** The API's sentence when an order or a reissue was refused; empty when there is none to show. */
  const submitError = ref('')

  /** The API's sentence when the files could not be downloaded; empty when there is none to show. */
  const downloadError = ref('')

  /** Whether the certificate is being read. */
  const loading = ref(false)

  /** Whether an order or a reissue is being sent. */
  const submitting = ref(false)

  /** Whether the files are being fetched. */
  const downloading = ref(false)

  /** Whether the owning scope has ended, so a late answer is dropped instead of kept. */
  let disposed = false

  /**
   * Reads the certificate. A refusal lands in {@link loadError}, except that of a service which is not a certificate.
   *
   * @returns Resolves when the read has ended.
   */
  const load = async (): Promise<void> => {
    loading.value = true
    loadError.value = ''
    try {
      const read = await api.fetchCertificate(serviceId)
      certificate.value = disposed ? null : read
    } catch (e: unknown) {
      if (apiErrorCode(e) === NOT_CERTIFICATE_CODE) {
        notCertificate.value = true
      } else {
        loadError.value = apiErrorMessage(e)
      }
    } finally {
      loading.value = false
    }
  }

  /**
   * Sends an order or a reissue and keeps the certificate the backend answers with.
   *
   * @param send - The call to make.
   * @returns How the attempt ended; a call while another one runs is not started and counts as failed.
   */
  const submit = async (send: () => Promise<ServiceCertificate>): Promise<ActionOutcome> => {
    if (submitting.value) {
      return ActionOutcome.Failed
    }
    submitting.value = true
    submitError.value = ''
    try {
      const changed = await send()
      certificate.value = disposed ? null : changed
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      submitError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      submitting.value = false
    }
  }

  /**
   * Orders the certificate. A refusal lands in {@link submitError}.
   *
   * @param body - The CSR, the names, the proof of control and the organisation where the product asks.
   * @returns How the attempt ended.
   */
  const order = (body: CertificateOrder): Promise<ActionOutcome> => submit(() => api.orderCertificate(serviceId, body))

  /**
   * Reissues the certificate with a new CSR. A refusal lands in {@link submitError}.
   *
   * @param request - The new CSR, the names and the proof of control.
   * @returns How the attempt ended.
   */
  const reissue = (request: CertificateRequest): Promise<ActionOutcome> => submit(() => api.reissueCertificate(serviceId, request))

  /**
   * Fetches the issued certificate and saves one of its files in the browser. A refusal lands in {@link downloadError}.
   *
   * @param file - Which file to save.
   * @returns How the attempt ended.
   */
  const download = async (file: CertificateFile): Promise<ActionOutcome> => {
    if (downloading.value) {
      return ActionOutcome.Failed
    }
    downloading.value = true
    downloadError.value = ''
    try {
      const issued = await api.downloadCertificate(serviceId)
      const contents: Record<CertificateFile, string> = {
        [CertificateFile.Leaf]: issued.certificatePem,
        [CertificateFile.Chain]: issued.chainPem,
        [CertificateFile.Full]: fullChainPem(issued.certificatePem, issued.chainPem)
      }
      saveBlob(new Blob([contents[file]], { type: PEM_MEDIA_TYPE }), CERTIFICATE_FILE_NAMES[file])
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      downloadError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      downloading.value = false
    }
  }

  onScopeDispose(() => {
    disposed = true
  })

  return { certificate, notCertificate, loadError, submitError, downloadError, loading, submitting, downloading, load, order, reissue, download }
}
