/**
 * GET /api/portal/client/services/:id/certificate/download
 * The issued certificate and its chain in PEM form, with the serial number and the validity. Nothing but the
 * service id is forwarded; the backend answers a refusal while nothing is issued.
 *
 * @module server/api/portal/client/services/[id]/certificate/download.get
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/certificate/download`)
})
