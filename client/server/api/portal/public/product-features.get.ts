/**
 * GET /api/portal/public/product-features
 *
 * Returns the specification lines behind the storefront's plan comparison table.
 *
 * Query params: gid (product group), pid (single product). Both are validated by `readCatalogQuery`
 * before they reach the cache key or the backend address, as the products route does: the cache is in
 * the Redis the sessions are in, and a visitor must not be able to grow it with free text.
 *
 * A backend without the endpoint, one running an older build than this client,
 * yields an empty list rather than an error, because the comparison table is an
 * addition to the plans page and must not be able to take the page down with it.
 *
 * @module server/api/portal/public/product-features.get
 */

import type { H3Event } from 'h3'
import { CATALOG_CACHE_BASE, readCatalogVersion } from '~/server/utils/catalog-version'
import { readCatalogQuery } from '~/server/utils/catalogQuery'

/**
 * Reads the specification lines from the backend. A failure is thrown, so it is never cached.
 *
 * @param event - The request event.
 * @returns The lines of the group or product asked for.
 */
const loadFeatures = async (event: H3Event): Promise<Record<string, unknown>[]> => {
  const { gid, pid } = readCatalogQuery(event)
  const params = new URLSearchParams()

  if (gid !== undefined) {
    params.set('groupId', String(gid))
  }
  if (pid !== undefined) {
    params.set('productId', String(pid))
  }

  const qs = params.toString()

  return await internalApiCall<Record<string, unknown>[]>(
    event, `/product-features${qs ? `?${qs}` : ''}`)
}

/** The shared cache of the lines. */
const cachedLoadFeatures = defineCachedEventHandler(loadFeatures, {
  name: 'backend-product-features',
  base: CATALOG_CACHE_BASE,
  // A minute, not the hour the products endpoint uses. This is edited far more
  // often than a product is: an operator adds a specification line, reloads the
  // plans page to check it, and would see nothing for the whole cache lifetime. An
  // hour of that reads as a broken feature, and the table is cheap enough to re-fetch.
  maxAge: 60,
  swr: true,
  getKey: async (event) => {
    const { gid, pid } = readCatalogQuery(event)
    return `v${await readCatalogVersion()}-product-features:${pid !== undefined ? `p${pid}` : (gid ?? 'all')}`
  },
})

/** Answers the lines; a refused filter is a 400, any other failure an empty list. */
export default defineEventHandler(async (event) => {
  readCatalogQuery(event)
  try {
    return await cachedLoadFeatures(event)
  } catch {
    return []
  }
})
