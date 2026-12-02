/**
 * GET /api/portal/client/services/:id/server/capabilities
 * Capabilities of the service's virtual server: which actions it offers right now. The backend
 * answers every flag false for a service that is not an active virtual server.
 * Nothing but the service id is forwarded; the server itself is resolved by the backend.
 *
 * @module server/api/portal/client/services/[id]/server/capabilities.get
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')
  return await internalApiCall<Record<string, unknown>>(event, `/me/services/${id}/server/capabilities`)
})
