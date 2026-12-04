/**
 * GET /api/portal/public/status/incidents
 *
 * The incidents announced within the last `days` days, open and resolved, newest first. Only the
 * single `days` value is forwarded; the backend validates its range.
 *
 * @module server/api/portal/public/status/incidents.get
 */

import { readQueryString } from '~/server/utils/readQueryString'
import type { StatusIncident } from '~/types/statuspage'

/** Handler: forwards `days` when given and passes the backend list through. */
export default defineEventHandler(async (event): Promise<StatusIncident[]> => {
  const days = readQueryString(getQuery(event).days)
  const endpoint = days === undefined
    ? '/public/status/incidents'
    : `/public/status/incidents?${new URLSearchParams({ days })}`
  return await internalApiCall<StatusIncident[]>(event, endpoint)
})
