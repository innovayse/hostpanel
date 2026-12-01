/**
 * GET /api/portal/client/services/:id/server/images
 * The images the service's virtual server can be rebuilt from.
 * Nothing but the service id is forwarded; the server itself is resolved by the backend.
 *
 * @module server/api/portal/client/services/[id]/server/images.get
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  return await internalApiCall<Record<string, unknown>[]>(event, `/me/services/${id}/server/images`)
})
