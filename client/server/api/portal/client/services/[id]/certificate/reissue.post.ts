/**
 * POST /api/portal/client/services/:id/certificate/reissue
 * Reissues an issued certificate with a new CSR and answers the certificate as it is after the request. Only the
 * fields `ReissueMyCertificateCommand` accepts are forwarded, and a field of the wrong type is refused here with 400
 * `BAD_BODY`; the backend validates the content and answers its own refusal in the reader's language.
 *
 * Body: { csrPem, sans, dcvMethod, approverEmail?, approverEmails? }
 *
 * @module server/api/portal/client/services/[id]/certificate/reissue.post
 */

import { HttpMethod } from '~/types/httpmethod'
import type { ServiceCertificate } from '~/types/servicecertificate'
import { readCertificateRequest } from '~/server/utils/certificateBody'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  const request = await readCertificateRequest(event)

  return await internalApiCall<ServiceCertificate>(event, `/me/services/${id}/certificate/reissue`, {
    method: HttpMethod.Post,
    body: request,
  })
})
