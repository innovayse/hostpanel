/**
 * The closed value sets of servers that a Playwright fixture also reads. The file imports nothing, so a spec
 * can load it in plain Node: `types/server.ts` pulls in the translation module, which needs the Vite build.
 */

/** Where a control panel module the server form offers comes from. */
export const ServerModuleSource = {
  /** The host's own code, or an id saved servers still carry. */
  BuiltIn: 'BuiltIn',
  /** An installed plugin declares it. */
  Plugin: 'Plugin',
} as const

/** Where a control panel module comes from. */
export type ServerModuleSource = (typeof ServerModuleSource)[keyof typeof ServerModuleSource]

/** How a server a virtual server platform holds and the services of the host stand to each other, as the reconciliation reports it. */
export const VirtualServerLinkState = {
  /** The platform holds the server and a live service points at it. */
  Linked: 'Linked',
  /** The platform holds the server and no live service points at it. */
  Unlinked: 'Unlinked',
  /** A live service points at a server the platform does not hold. */
  ServiceMissing: 'ServiceMissing',
} as const

/** One of the {@link VirtualServerLinkState} values. */
export type VirtualServerLinkState = (typeof VirtualServerLinkState)[keyof typeof VirtualServerLinkState]

/** Whether a server the platform holds is switched on or off. */
export const VirtualServerRemoteStatus = {
  /** The server is active. */
  Active: 'Active',
  /** The server is suspended. */
  Suspended: 'Suspended',
} as const

/** One of the {@link VirtualServerRemoteStatus} values. */
export type VirtualServerRemoteStatus = (typeof VirtualServerRemoteStatus)[keyof typeof VirtualServerRemoteStatus]

/** The answers of the virtual server reads that mean "this server has none to show" rather than a failure. */
export const VirtualServerUnavailableCode = {
  /** The server's module is not served by a virtual server plugin. */
  NotVirtualServer: 'SERVER_NOT_VIRTUAL_SERVER',
  /** The plugin cannot do the read (it does not list its servers, plans or images). */
  NotSupported: 'PANEL_OPERATION_NOT_SUPPORTED',
} as const

/** One of the {@link VirtualServerUnavailableCode} values. */
export type VirtualServerUnavailableCode = (typeof VirtualServerUnavailableCode)[keyof typeof VirtualServerUnavailableCode]
