/**
 * Pure helpers of the virtual server area: the size formatting and the meters the usage panel draws from a reading.
 *
 * @module utils/virtualServer
 */

import type { VirtualServerMeterReading, VirtualServerUsage } from '~/types/virtualserver'
import { VirtualServerMeter } from '~/types/virtualserver'
import { usagePercent } from '~/utils/serviceUsage'

/** Unit symbols, smallest first; each is 1024 times the one before. */
const UNITS = ['B', 'KB', 'MB', 'GB', 'TB'] as const

/** The size of one step between two units. */
const STEP = 1024

/** The most fraction digits shown. */
const MAX_FRACTION_DIGITS = 1

/**
 * Formats a size in bytes with the largest unit that keeps the number at 1 or above.
 *
 * @param bytes - The size in bytes; a negative or non-finite value reads as 0.
 * @returns The size and its unit, for example `1.5 GB` or `512 B`.
 */
export const formatBytes = (bytes: number): string => {
  const size = Number.isFinite(bytes) && bytes > 0 ? bytes : 0
  const exponent = size === 0 ? 0 : Math.min(UNITS.length - 1, Math.floor(Math.log(size) / Math.log(STEP)))
  const value = new Intl.NumberFormat(undefined, { maximumFractionDigits: MAX_FRACTION_DIGITS }).format(size / STEP ** exponent)
  return `${value} ${UNITS[exponent]}`
}

/**
 * Reads one size figure with its allowance.
 *
 * @param meter - What the figure is.
 * @param used - Use in bytes, or null when not reported.
 * @param limit - Allowance in bytes, or null when not reported.
 * @returns The reading, or null when the use was not reported.
 */
const sizeReading = (meter: VirtualServerMeter, used: number | null, limit: number | null): VirtualServerMeterReading | null => {
  if (used === null) {
    return null
  }
  const hasLimit = limit !== null && limit > 0
  // The ratio does not depend on the unit, so the megabyte-named helper serves bytes as well.
  return { meter, used: formatBytes(used), limit: hasLimit ? formatBytes(limit) : null, percent: hasLimit ? usagePercent(used, limit) : null }
}

/**
 * Lists the figures a reading carries, in display order.
 *
 * @param usage - The reading, or null before one was made.
 * @returns Processor, memory, disk and traffic, leaving out each one the provider did not report.
 */
export const virtualServerMeters = (usage: VirtualServerUsage | null): VirtualServerMeterReading[] => {
  if (usage === null) {
    return []
  }
  const cpu: VirtualServerMeterReading | null = usage.cpuPercent === null
    ? null
    : { meter: VirtualServerMeter.Cpu, used: `${Math.round(usage.cpuPercent)}%`, limit: null, percent: usagePercent(usage.cpuPercent, 100) }
  return [
    cpu,
    sizeReading(VirtualServerMeter.Memory, usage.memoryUsedBytes, usage.memoryLimitBytes),
    sizeReading(VirtualServerMeter.Disk, usage.diskUsedBytes, usage.diskLimitBytes),
    sizeReading(VirtualServerMeter.Bandwidth, usage.bandwidthUsedBytes, usage.bandwidthLimitBytes)
  ].filter((reading): reading is VirtualServerMeterReading => reading !== null)
}
