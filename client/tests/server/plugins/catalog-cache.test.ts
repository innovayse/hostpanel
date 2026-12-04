/**
 * Tests for `server/plugins/catalog-cache.ts`: the catalogue cache is mounted on Redis only when
 * the portal has one.
 *
 * @module tests/server/plugins/catalog-cache.test
 */

import { beforeEach, describe, expect, it, vi } from 'vitest'

/** The options the driver was built with. */
const driver = vi.fn((options: Record<string, unknown>) => ({ options }))

vi.mock('unstorage/drivers/redis', () => ({ default: driver }))

/** The mount calls the plugin made. */
const mount = vi.fn()

beforeEach(() => {
  vi.resetModules()
  driver.mockClear()
  mount.mockClear()
  vi.stubGlobal('defineNitroPlugin', (plugin: () => void) => plugin)
  vi.stubGlobal('useStorage', () => ({ mount }))
})

/**
 * Runs the plugin against a Redis setting.
 *
 * @param sessionRedis - The setting the plugin sees.
 */
const runPlugin = async (sessionRedis: string): Promise<void> => {
  vi.stubGlobal('useRuntimeConfig', () => ({ sessionRedis }))
  const module = await import('~/server/plugins/catalog-cache') as unknown as { default: () => void }
  module.default()
}

describe('catalog-cache plugin', () => {
  it('mounts nothing without Redis', async () => {
    await runPlugin('')

    expect(mount).not.toHaveBeenCalled()
  })

  it('mounts the catalogue storage on the configured Redis, with an expiry', async () => {
    await runPlugin('redis-host:6380')

    expect(driver).toHaveBeenCalledWith(expect.objectContaining({ host: 'redis-host', port: 6380, base: 'hostpanel:portal-cache', ttl: 7200, commandTimeout: 300, connectTimeout: 1000 }))
    expect(mount).toHaveBeenCalledWith('catalog', expect.anything())
  })
})
