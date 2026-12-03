/**
 * Pure helpers of the public status page: the tone a state is drawn in, the colour of one uptime
 * bar and how an uptime share is written.
 *
 * @module utils/statusPage
 */

import { StatusComponentState, StatusIncidentState } from '~/types/statuspage'
import { UiTone } from '~/utils/ui/enums'

/** A day at or above this share of successful checks is drawn as fully up. */
export const UPTIME_HEALTHY_PERCENT = 99.5

/** A day below this share of successful checks is drawn as an outage. */
export const UPTIME_OUTAGE_PERCENT = 95

/** Badge tone per component state. */
const COMPONENT_TONES: Record<StatusComponentState, UiTone> = {
  [StatusComponentState.Operational]: UiTone.Success,
  [StatusComponentState.Maintenance]: UiTone.Info,
  [StatusComponentState.Degraded]: UiTone.Warning,
  [StatusComponentState.Outage]: UiTone.Danger
}

/** Badge tone per incident state. */
const INCIDENT_TONES: Record<StatusIncidentState, UiTone> = {
  [StatusIncidentState.Investigating]: UiTone.Danger,
  [StatusIncidentState.Identified]: UiTone.Warning,
  [StatusIncidentState.Monitoring]: UiTone.Info,
  [StatusIncidentState.Resolved]: UiTone.Success
}

/**
 * The tone a component state is drawn in. An unknown state is neutral, never a false "all good".
 *
 * @param state - The component state as the API sent it.
 * @returns The badge tone.
 */
export const componentStateTone = (state: StatusComponentState): UiTone =>
  COMPONENT_TONES[state] ?? UiTone.Default

/**
 * The tone an incident state is drawn in. An unknown state is neutral.
 *
 * @param state - The incident state as the API sent it.
 * @returns The badge tone.
 */
export const incidentStateTone = (state: StatusIncidentState): UiTone =>
  INCIDENT_TONES[state] ?? UiTone.Default

/**
 * The fill class of one day's uptime bar.
 *
 * @param percent - Share of the day's checks that succeeded, or null when none ran.
 * @returns A Tailwind background class.
 */
export const uptimeBarClass = (percent: number | null): string => {
  if (percent === null) {
    return 'bg-surface-inset'
  }
  if (percent >= UPTIME_HEALTHY_PERCENT) {
    return 'bg-status-green'
  }
  return percent >= UPTIME_OUTAGE_PERCENT ? 'bg-status-yellow' : 'bg-status-red'
}

/**
 * Writes an uptime share with two decimals, in the reader's number format.
 *
 * @param percent - Share 0 to 100, or null when no check ran.
 * @param locale - The reader's locale.
 * @returns The formatted share with a percent sign, or null when there is no figure.
 */
export const formatUptime = (percent: number | null, locale: string): string | null =>
  percent === null
    ? null
    : new Intl.NumberFormat(locale, { style: 'percent', minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(percent / 100)
