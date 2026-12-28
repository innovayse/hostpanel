/**
 * GET /api/portal/client/domains/:id/contacts
 * Returns the administrative, technical and financial contacts of a domain via the C# backend,
 * forwarded as is (the backend's `DomainRoleContactsDto`).
 */
export default defineEventHandler(async (event) => {
  const id = requireRouteParam(event, 'id')

  return await internalApiCall<Record<string, unknown>>(event, `/me/domains/${id}/contacts`)
})
