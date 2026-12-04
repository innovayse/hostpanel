/**
 * GET /api/portal/public/status
 *
 * The public status overview: the overall state, every component by group and the open incidents.
 * Anonymous: visitors need it exactly when they cannot sign in.
 *
 * @module server/api/portal/public/status.get
 */

import type { StatusOverview } from '~/types/statuspage'

/** Handler: the backend's overview, passed through as sent. */
export default defineEventHandler(async (event): Promise<StatusOverview> =>
  await internalApiCall<StatusOverview>(event, '/public/status'))
