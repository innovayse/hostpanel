/**
 * Nitro plugin: keep the public catalogue cache in Redis.
 *
 * With Redis every copy of the portal shares one cache. Without it nothing is mounted and the cache
 * stays in the process, which is right for a single one.
 *
 * @module server/plugins/catalog-cache
 */

import redisDriver from 'unstorage/drivers/redis'
import { CATALOG_CACHE_BASE, CATALOG_CACHE_TTL_SECONDS, CATALOG_REDIS_LIMITS } from '~/server/utils/catalog-version'
import { parseRedisConnection } from '~/server/utils/redis-connection'

/** Mounts the Redis storage the cached catalogue routes write to. */
export default defineNitroPlugin(() => {
  const options = parseRedisConnection(useRuntimeConfig().sessionRedis as string | undefined)
  if (!options) {
    return
  }
  useStorage().mount(CATALOG_CACHE_BASE, redisDriver({
    ...options,
    base: 'hostpanel:portal-cache',
    // Entries of an older catalogue version are never read again; this removes them.
    ttl: CATALOG_CACHE_TTL_SECONDS,
    ...CATALOG_REDIS_LIMITS
  }))
})
