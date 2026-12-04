/**
 * GET /api/portal/client/services/:id/certificate
 * The TLS certificate of a certificate service: its status, names, validation steps and validity. Nothing but the
 * service id is forwarded; a service that is not a certificate is answered with `SERVICE_NOT_CERTIFICATE`.
 *
 * @module server/api/portal/client/services/[id]/certificate.get
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/certificate`)
})
