/**
 * GET /api/portal/client/services/:id/licence
 * The licence of a licence service: the address it is bound to, its kind, status and end date. Nothing but the
 * service id is forwarded; the backend resolves the licence itself and never answers a licence key.
 *
 * @module server/api/portal/client/services/[id]/licence.get
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/licence`)
})
