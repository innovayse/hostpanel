/**
 * Tests for the cache keys of the two cached catalogue routes: both lead with the catalogue version
 * and both write under the catalogue storage.
 *
 * @module tests/server/api/portal/public/catalog-cache-key.test
 */

import { beforeEach, describe, expect, it, vi } from 'vitest'
import { makeEvent } from '../../../../helpers/bffHarness'

/** What the stand-in Redis answers for the version counter. */
const version = vi.hoisted(() => vi.fn<() => Promise<string>>())

// A stand-in client: the routes read the counter through the real module.
vi.mock('ioredis', () => ({
  default: class FakeRedis {
    /** Reads the counter. */
    get = version
  }
}))

/** The cache options of a route, as far as these tests read them. */
interface CacheOptions {
  /** Storage mount. */
  base: string
  /** Key builder. */
  getKey: (event: unknown) => Promise<string>
}

/** The options each imported route registered, in import order. */
const registered: CacheOptions[] = []

beforeEach(() => {
  vi.resetModules()
  registered.length = 0
  vi.stubGlobal('useRuntimeConfig', () => ({ sessionRedis: 'redis-host:6379' }))
  vi.stubGlobal('defineCachedEventHandler', <T>(handler: T, options: CacheOptions): T => {
    registered.push(options)
    return handler
  })
})

describe.each([
  ['products', () => import('~/server/api/portal/public/products.get')],
  ['product features', () => import('~/server/api/portal/public/product-features.get')]
])('the cache of %s', (_name, load) => {
  it('is kept in the catalogue storage under a key that changes with the version', async () => {
    await load()
    const options = registered[0]!

    version.mockResolvedValue('1')
    const before = await options.getKey(makeEvent({ query: { pid: '2' } }))
    version.mockResolvedValue('2')
    const after = await options.getKey(makeEvent({ query: { pid: '2' } }))

    expect(options.base).toBe('catalog')
    expect(before.startsWith('v1-')).toBe(true)
    expect(after).toBe(before.replace('v1-', 'v2-'))
  })
})

describe('the cache of product features', () => {
  it('is not given an answer when the backend cannot supply the features', async () => {
    const handlers: ((event: unknown) => Promise<unknown>)[] = []
    vi.stubGlobal('defineCachedEventHandler', (handler: (event: unknown) => Promise<unknown>) => {
      handlers.push(handler)
      return handler
    })
    vi.stubGlobal('internalApiCall', () => Promise.reject(new Error('refused')))
    await import('~/server/api/portal/public/product-features.get')

    await expect(handlers[0]!(makeEvent())).rejects.toThrow('refused')
  })
})
