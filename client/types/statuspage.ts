/**
 * The public status page as the API serves it: component and incident states, the overview, the
 * incident timeline and the uptime history. The enum values are the names the API serializes.
 *
 * @module types/statuspage
 */

/** What a visitor is told about one component, from the calmest to the most severe. */
export enum StatusComponentState {
  /** The component works as expected. */
  Operational = 'Operational',
  /** The component is under planned maintenance. */
  Maintenance = 'Maintenance',
  /** The component works, but slower or with part of its features failing. */
  Degraded = 'Degraded',
  /** The component is down. */
  Outage = 'Outage'
}

/** Where an incident stands in its timeline, from the first report to the all clear. */
export enum StatusIncidentState {
  /** The problem is reported and the cause is being looked for. */
  Investigating = 'Investigating',
  /** The cause is known and a fix is being prepared. */
  Identified = 'Identified',
  /** A fix is in place and its effect is being watched. */
  Monitoring = 'Monitoring',
  /** The problem is over. */
  Resolved = 'Resolved'
}

/** The spans the uptime history can be read over, in days. */
export enum StatusUptimeWindow {
  /** The last 30 days. */
  Days30 = 30,
  /** The last 60 days. */
  Days60 = 60,
  /** The last 90 days. */
  Days90 = 90
}

/** One component of the status page and the state it is in. */
export interface StatusComponent {
  /** The component's id. */
  id: number
  /** The display name. */
  name: string
  /** What the component covers, or null. */
  description: string | null
  /** The state shown now. */
  state: StatusComponentState
}

/** A heading of the status page with its components in display order. */
export interface StatusComponentGroup {
  /** The group's id. */
  id: number
  /** The display name. */
  name: string
  /** The components, in display order. */
  components: StatusComponent[]
}

/** One entry of an incident's timeline. */
export interface StatusIncidentUpdate {
  /** The entry's id. */
  id: number
  /** What the operator told the visitors. */
  message: string
  /** The state the incident moved to with this entry. */
  state: StatusIncidentState
  /** ISO moment the entry was posted. */
  createdAt: string
}

/** An incident announced on the status page, with its timeline. */
export interface StatusIncident {
  /** The incident's id. */
  id: number
  /** The headline. */
  title: string
  /** Where the incident stands now. */
  state: StatusIncidentState
  /** ISO moment the incident was announced. */
  startedAt: string
  /** ISO moment it was resolved, or null while open. */
  resolvedAt: string | null
  /** The timeline, newest first. */
  updates: StatusIncidentUpdate[]
}

/** The top of the status page: the overall state, every component and the open incidents. */
export interface StatusOverview {
  /** The most severe state among all components. */
  overallState: StatusComponentState
  /** The groups in display order. */
  groups: StatusComponentGroup[]
  /** The unresolved incidents, newest first. */
  activeIncidents: StatusIncident[]
}

/** One bar of a component's uptime history. */
export interface StatusUptimeDay {
  /** The UTC day, `YYYY-MM-DD`. */
  date: string
  /** Share of that day's checks that succeeded, 0 to 100, or null when none ran. */
  uptimePercent: number | null
}

/** The uptime of one component over the window. */
export interface StatusComponentUptime {
  /** The component's id. */
  id: number
  /** The display name. */
  name: string
  /** Share of the window's checks that succeeded, 0 to 100, or null when none ran. */
  uptimePercent: number | null
  /** One entry per UTC day, oldest first. */
  daily: StatusUptimeDay[]
}

/** The uptime of every component over one window. */
export interface StatusUptime {
  /** The window's length, in days. */
  days: number
  /** The components in page order. */
  components: StatusComponentUptime[]
}
