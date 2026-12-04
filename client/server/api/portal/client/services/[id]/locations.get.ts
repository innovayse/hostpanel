/**
 * GET /api/portal/client/services/:id/locations
 * Names every location the product of one of the signed-in client's services allows, so the service screen shows its location by
 * name whether the product fixes it or lets the client choose, via the C# backend.
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<Record<string, unknown>[]>(event, `/me/services/${id}/locations`)
})
