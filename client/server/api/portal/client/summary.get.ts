/**
 * GET /api/portal/client/summary
 * Returns the counts the portal's bell and side menu show on every page (unpaid invoices, services, services waiting for
 * setup, domains, domains close to expiry, open tickets), the backend `MyPortalSummaryDto` as it is sent. A count the
 * signed-in person's permissions do not cover is null.
 *
 * @module server/api/portal/client/summary.get
 */

export default defineEventHandler(async (event) => {
  return await internalApiCall<Record<string, number | null>>(event, '/clients/me/summary')
})
