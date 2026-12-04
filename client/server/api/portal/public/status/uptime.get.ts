/**
 * GET /api/portal/public/status/uptime
 *
 * The uptime of every component over the last 30, 60 or 90 days, with the daily series for the
 * uptime bars. Only the single `days` value is forwarded; the backend validates it.
 *
 * @module server/api/portal/public/status/uptime.get
 */

import { readQueryString } from '~/server/utils/readQueryString'
import type { StatusUptime } from '~/types/statuspage'

/** Handler: forwards `days` when given and passes the backend figures through. */
export default defineEventHandler(async (event): Promise<StatusUptime> => {
  const days = readQueryString(getQuery(event).days)
  const endpoint = days === undefined
    ? '/public/status/uptime'
    : `/public/status/uptime?${new URLSearchParams({ days })}`
  return await internalApiCall<StatusUptime>(event, endpoint)
})
