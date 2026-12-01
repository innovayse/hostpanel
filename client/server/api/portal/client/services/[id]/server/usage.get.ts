/**
 * GET /api/portal/client/services/:id/server/usage
 * Live state and resource use of the service's virtual server, read from the provider by the backend.
 * Nothing but the service id is forwarded; the server itself is resolved by the backend.
 *
 * @module server/api/portal/client/services/[id]/server/usage.get
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/server/usage`)
})
