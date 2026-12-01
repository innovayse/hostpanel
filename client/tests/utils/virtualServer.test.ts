/**
 * Tests for the pure helpers of the virtual server area.
 *
 * @module tests/utils/virtualServer.test
 */

import { describe, expect, it } from 'vitest'
import type { VirtualServerUsage } from '~/types/virtualserver'
import { VirtualServerMeter } from '~/types/virtualserver'
import { formatBytes, virtualServerMeters } from '~/utils/virtualServer'

/**
 * Strips the grouping and decimal separator so an assertion does not depend on the ICU build.
 *
 * @param text - A formatted size.
 * @returns The text with its digits and unit only, and the separator replaced by a dot.
 */
const plain = (text: string): string => text.replace(/[\s,]/g, (char) => (char === ',' ? '.' : ''))

describe('formatBytes', () => {
  it.each([
    [0, '0B'],
    [512, '512B'],
    [1024, '1KB'],
    [1536, '1.5KB'],
    [5 * 1024 ** 2, '5MB'],
    [4 * 1024 ** 3, '4GB'],
    [1024 ** 4, '1TB'],
  ])('writes %d bytes as %s', (bytes, expected) => {
    expect(plain(formatBytes(bytes))).toBe(expected)
  })

  it('stops at terabytes for a larger size', () => {
    expect(formatBytes(2048 * 1024 ** 4)).toMatch(/TB$/)
  })

  it.each([-5, Number.NaN, Number.POSITIVE_INFINITY])('reads %s as 0', (bytes) => {
    expect(formatBytes(bytes)).toBe('0 B')
  })
})

/** A reading that reports nothing but when it was read. */
const EMPTY: VirtualServerUsage = {
  state: null,
  cpuPercent: null,
  memoryUsedBytes: null,
  memoryLimitBytes: null,
  diskUsedBytes: null,
  diskLimitBytes: null,
  bandwidthUsedBytes: null,
  bandwidthLimitBytes: null,
  readAt: '2030-01-01T00:00:00Z'
}

describe('virtualServerMeters', () => {
  it('draws nothing before a reading is made or when nothing was reported', () => {
    expect(virtualServerMeters(null)).toEqual([])
    expect(virtualServerMeters(EMPTY)).toEqual([])
  })

  it('writes every reported figure in display order with its fill', () => {
    const meters = virtualServerMeters({
      ...EMPTY,
      cpuPercent: 12.4,
      memoryUsedBytes: 512 * 1024 ** 2,
      memoryLimitBytes: 2 * 1024 ** 3,
      diskUsedBytes: 10 * 1024 ** 3,
      diskLimitBytes: 40 * 1024 ** 3,
      bandwidthUsedBytes: 1024 ** 3,
      bandwidthLimitBytes: 4 * 1024 ** 3
    })

    expect(meters.map((m) => m.meter)).toEqual([VirtualServerMeter.Cpu, VirtualServerMeter.Memory, VirtualServerMeter.Disk, VirtualServerMeter.Bandwidth])
    expect(meters[0]).toMatchObject({ used: '12%', limit: null, percent: 12.4 })
    expect(meters[1]).toMatchObject({ percent: 25 })
    expect(meters[2]).toMatchObject({ percent: 25 })
    expect(meters[3]).toMatchObject({ percent: 25 })
  })

  it('leaves out a figure the provider did not report', () => {
    const meters = virtualServerMeters({ ...EMPTY, diskUsedBytes: 1024, diskLimitBytes: 4096 })

    expect(meters.map((m) => m.meter)).toEqual([VirtualServerMeter.Disk])
  })

  it('writes a use with no allowance without a bar', () => {
    const [meter] = virtualServerMeters({ ...EMPTY, memoryUsedBytes: 2048, memoryLimitBytes: null })

    expect(meter).toMatchObject({ meter: VirtualServerMeter.Memory, limit: null, percent: null })
  })

  it('treats a zero allowance as none and caps a full one at 100', () => {
    const meters = virtualServerMeters({ ...EMPTY, memoryUsedBytes: 10, memoryLimitBytes: 0, diskUsedBytes: 5000, diskLimitBytes: 1000 })

    expect(meters[0]).toMatchObject({ limit: null, percent: null })
    expect(meters[1]).toMatchObject({ percent: 100 })
  })

  it('ignores an allowance whose use was not reported', () => {
    expect(virtualServerMeters({ ...EMPTY, memoryLimitBytes: 4096 })).toEqual([])
  })
})
