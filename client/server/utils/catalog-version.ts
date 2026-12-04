/**
 * The version of the public catalogue, which the API raises after every saved change to it.
 *
 * The guest catalogue is cached with this number in its key, so a change in the admin panel is on the
 * next page a guest opens: entries written under an older number are never read again and expire.
 *
 * The Redis key is a contract with the API (`PortalCatalogVersion` in the backend). Change both together.
 *
 * @module server/utils/catalog-version
 */

import Redis from 'ioredis'
import { parseRedisConnection } from '~/server/utils/redis-connection'

/** The storage mount the cached catalogue routes write under. */
export const CATALOG_CACHE_BASE = 'catalog'

/** How long an entry stays in Redis: longer than any route's cache lifetime, so stale answers still serve. */
export const CATALOG_CACHE_TTL_SECONDS = 7200

/** Key of the counter the API raises. */
export const CATALOG_VERSION_KEY = 'hostpanel:portal-catalog-version'

/**
 * How the catalogue's Redis clients give up: a storefront page must not wait on an unreachable Redis,
 * it reads the API instead.
 */
export const CATALOG_REDIS_LIMITS = { maxRetriesPerRequest: 1, commandTimeout: 300, connectTimeout: 1000 } as const

/** The version used before the first change and without Redis. */
export const INITIAL_CATALOG_VERSION = '0'

/** The part of the Redis client this module uses, so a test can hand in its own. */
export type CatalogRedisClient = Pick<Redis, 'get'>

/** The client the server uses, built on first use; undefined until then. */
let activeClient: CatalogRedisClient | null | undefined

/**
 * The Redis client of the configured connection.
 *
 * @returns The client, or null when the portal runs without Redis.
 */
const useCatalogRedis = (): CatalogRedisClient | null => {
  if (activeClient === undefined) {
    const options = parseRedisConnection(useRuntimeConfig().sessionRedis as string | undefined)
    activeClient = options ? new Redis({ ...options, ...CATALOG_REDIS_LIMITS }) : null
  }
  return activeClient
}

/** The version last read from Redis. */
let lastReadVersion: string = INITIAL_CATALOG_VERSION

/**
 * Reads the current catalogue version.
 *
 * @param client - The Redis client; the configured one by default.
 * @returns The version; {@link INITIAL_CATALOG_VERSION} when there is none to read. A failed read
 *   does not fail the page: it answers the version last read, so older entries are not served again.
 */
export const readCatalogVersion = async (client: CatalogRedisClient | null = useCatalogRedis()): Promise<string> => {
  if (!client) {
    return INITIAL_CATALOG_VERSION
  }
  try {
    lastReadVersion = await client.get(CATALOG_VERSION_KEY) ?? INITIAL_CATALOG_VERSION
    return lastReadVersion
  } catch {
    return lastReadVersion
  }
}
