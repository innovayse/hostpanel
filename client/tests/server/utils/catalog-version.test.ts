/**
 * Tests for `server/utils/catalog-version.ts`: the version is the API's counter, and a missing
 * counter, a missing Redis or a failed read never fails the page.
 *
 * @module tests/server/utils/catalog-version.test
 */

import { describe, expect, it, vi } from 'vitest'
import { CATALOG_VERSION_KEY, readCatalogVersion } from '~/server/utils/catalog-version'

describe('readCatalogVersion', () => {
  it('reads the counter under the key the API raises', async () => {
    const get = vi.fn().mockResolvedValue('7')

    await expect(readCatalogVersion({ get })).resolves.toBe('7')
    expect(get).toHaveBeenCalledWith('hostpanel:portal-catalog-version')
    expect(CATALOG_VERSION_KEY).toBe('hostpanel:portal-catalog-version')
  })

  it('is the initial version before the first change', async () => {
    await expect(readCatalogVersion({ get: vi.fn().mockResolvedValue(null) })).resolves.toBe('0')
  })

  it('is the initial version without Redis', async () => {
    await expect(readCatalogVersion(null)).resolves.toBe('0')
  })

  it('keeps the version it last read while Redis cannot be read', async () => {
    await readCatalogVersion({ get: vi.fn().mockResolvedValue('9') })

    await expect(readCatalogVersion({ get: vi.fn().mockRejectedValue(new Error('down')) })).resolves.toBe('9')
  })

  it('does not fail when Redis cannot be read', async () => {
    vi.resetModules()
    const fresh = await import('~/server/utils/catalog-version')

    await expect(fresh.readCatalogVersion({ get: vi.fn().mockRejectedValue(new Error('down')) })).resolves.toBe('0')
  })
})
