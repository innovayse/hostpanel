/**
 * The virtual server area of the client portal: what `api/me/services/{id}/server` answers for a service that runs on a
 * virtual server plugin, and the closed sets the server actions card branches on. Sizes are in bytes, as the platform
 * reports them, so no unit is ever guessed.
 *
 * @module types/virtualserver
 */

/** An action the reader can take on their virtual server; the wire value is the action's route segment. */
export enum VirtualServerAction {
  /** Power the server on. */
  Start = 'start',
  /** Power the server off. */
  Stop = 'stop',
  /** Restart the server. */
  Reboot = 'reboot',
  /** Reinstall the server from an image, erasing its disk. */
  Rebuild = 'rebuild',
  /** Set a new root password. */
  ResetRootPassword = 'root-password',
  /** Open the server's web console. */
  Console = 'console',
  /** Read the server's state and resource use. */
  Usage = 'usage'
}

/** The power and lifecycle state a platform reports for a virtual server. */
export enum VirtualServerState {
  /** Powered on. */
  Running = 'Running',
  /** Powered off. */
  Stopped = 'Stopped',
  /** Suspended by the platform. */
  Suspended = 'Suspended',
  /** Still being created or rebuilt. */
  Provisioning = 'Provisioning'
}

/** One measured resource on the usage panel. */
export enum VirtualServerMeter {
  /** Processor load. */
  Cpu = 'cpu',
  /** Memory. */
  Memory = 'memory',
  /** Disk space. */
  Disk = 'disk',
  /** Traffic in the current period. */
  Bandwidth = 'bandwidth'
}

/** What the card may offer for a service: the one source of truth for which actions are shown. */
export interface VirtualServerCapabilities {
  /** Whether the service runs on a virtual server plugin at all; false hides the card. */
  isVirtualServer: boolean
  /** The actions the plugin supports and the service's state allows. */
  actions: VirtualServerAction[]
}

/** An image a server can be rebuilt from. */
export interface VirtualServerImage {
  /** The platform's image id, sent back on a rebuild. */
  id: string
  /** The name shown to the reader. */
  name: string
}

/** A web console session; short-lived, opened once and never stored. */
export interface VirtualServerConsole {
  /** The https address of the console. */
  url: string
  /** When the address stops working (ISO 8601). */
  expiresAt: string
}

/** The one-time root password a rebuild or a password reset answers with. */
export interface VirtualServerSecret {
  /** The new root password; shown once and never stored. */
  password: string
}

/** One live reading of a virtual server; a figure the platform does not report is null. */
export interface VirtualServerUsage {
  /** Power and lifecycle state; null when the platform reports none. */
  state: VirtualServerState | null
  /** Processor use, 0 to 100; null when not reported. */
  cpuPercent: number | null
  /** Memory in use, in bytes; null when not reported. */
  memoryUsedBytes: number | null
  /** Memory the plan allows, in bytes; null when not reported. */
  memoryLimitBytes: number | null
  /** Disk in use, in bytes; null when not reported. */
  diskUsedBytes: number | null
  /** Disk the plan allows, in bytes; null when not reported. */
  diskLimitBytes: number | null
  /** Traffic used in the period, in bytes; null when not reported. */
  bandwidthUsedBytes: number | null
  /** Traffic the plan allows in the period, in bytes; null when not reported. */
  bandwidthLimitBytes: number | null
  /** When the platform was read (ISO 8601). */
  readAt: string
}

/** One meter of the usage panel, ready to draw. */
export interface VirtualServerMeterReading {
  /** What is measured. */
  meter: VirtualServerMeter
  /** The amount in use, formatted for the reader. */
  used: string
  /** The allowance, formatted; null when there is none. */
  limit: string | null
  /** Share of the allowance in use, 0 to 100; null when there is no allowance. */
  percent: number | null
}
