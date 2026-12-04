/**
 * POST /api/portal/client/services/:id/certificate
 * Orders the certificate of a service that waits for its configuration and answers the certificate as it is after
 * the order. Only the fields `SubmitMyCertificateCommand` accepts are forwarded, and a field of the wrong type is
 * refused here with 400 `BAD_BODY`; the backend validates the CSR, the names, the proof of control and the
 * organisation, and answers its own refusal in the reader's language.
 *
 * Body: { csrPem, sans, dcvMethod, approverEmail?, approverEmails?, organization? }
 *
 * @module server/api/portal/client/services/[id]/certificate.post
 */

import { HttpMethod } from '~/types/httpmethod'
import type { ServiceCertificate } from '~/types/servicecertificate'
import { readCertificateOrder } from '~/server/utils/certificateBody'

export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  const order = await readCertificateOrder(event)

  return await internalApiCall<ServiceCertificate>(event, `/me/services/${id}/certificate`, {
    method: HttpMethod.Post,
    body: order,
  })
})
