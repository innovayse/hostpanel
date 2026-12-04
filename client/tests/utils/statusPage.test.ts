/**
 * Tests for the status page helpers: state tones, uptime bar colours and the uptime figure.
 *
 * @module tests/utils/statusPage.test
 */

import { describe, expect, it } from 'vitest'
import { StatusComponentState, StatusIncidentState } from '~/types/statuspage'
import { componentStateTone, formatUptime, incidentStateTone, uptimeBarClass } from '~/utils/statusPage'
import { UiTone } from '~/utils/ui/enums'

describe('utils/statusPage', () => {
  it('draws each component state in its tone', () => {
    expect(componentStateTone(StatusComponentState.Operational)).toBe(UiTone.Success)
    expect(componentStateTone(StatusComponentState.Maintenance)).toBe(UiTone.Info)
    expect(componentStateTone(StatusComponentState.Degraded)).toBe(UiTone.Warning)
    expect(componentStateTone(StatusComponentState.Outage)).toBe(UiTone.Danger)
  })

  it('draws an unknown state neutral instead of green', () => {
    expect(componentStateTone('Unknown' as StatusComponentState)).toBe(UiTone.Default)
    expect(incidentStateTone('Unknown' as StatusIncidentState)).toBe(UiTone.Default)
  })

  it('draws each incident state in its tone', () => {
    expect(incidentStateTone(StatusIncidentState.Investigating)).toBe(UiTone.Danger)
    expect(incidentStateTone(StatusIncidentState.Identified)).toBe(UiTone.Warning)
    expect(incidentStateTone(StatusIncidentState.Monitoring)).toBe(UiTone.Info)
    expect(incidentStateTone(StatusIncidentState.Resolved)).toBe(UiTone.Success)
  })

  it('colours an uptime bar by the day share', () => {
    expect(uptimeBarClass(null)).toBe('bg-surface-inset')
    expect(uptimeBarClass(100)).toBe('bg-status-green')
    expect(uptimeBarClass(99.5)).toBe('bg-status-green')
    expect(uptimeBarClass(99.4)).toBe('bg-status-yellow')
    expect(uptimeBarClass(95)).toBe('bg-status-yellow')
    expect(uptimeBarClass(94.9)).toBe('bg-status-red')
  })

  it('writes the uptime share with two decimals, or nothing without a figure', () => {
    expect(formatUptime(99.987, 'en')).toBe('99.99%')
    expect(formatUptime(100, 'en')).toBe('100.00%')
    expect(formatUptime(null, 'en')).toBeNull()
  })
})
