/**
 * Server records, the control panel module set and its localised labels.
 */

import { translate } from '@/lib/translate'
import { ServerModuleSource } from '@/types/serverenums'
import type { VirtualServerLinkState, VirtualServerRemoteStatus } from '@/types/serverenums'

/**
 * The module ids the host names itself (a plain Linux server with no control panel), spelled as a server stores them. A server's module
 * is an open id: it can also be one an installed panel plugin declares, which the module list the API answers names.
 */
export const ServerModule = {
  Linux: 'Linux',
} as const

/** An id the host itself knows. */
export type ServerModule = (typeof ServerModule)[keyof typeof ServerModule]

/** One control panel module an administrator can give a server (`GET /admin/servers/modules`). */
export interface ServerModuleOptionDto {
  /** The id a server stores, in the spelling the host keeps for it. */
  id: string
  /** The host's name for a built in module, the plugin's name for a plugin one. */
  name: string
  /** Where the module comes from. */
  source: ServerModuleSource
  /** Whether the plugin that serves the module declares reseller account support; false for a built in module. */
  supportsReseller: boolean
}

/** A size a virtual server platform offers for a product (`GET /admin/servers/{id}/virtual-server/plans`). */
export interface VirtualServerPlanDto {
  /** The plan name exactly as the platform knows it; a product stores it as its package. */
  name: string
  /** The name to show people, or null to show `name`; it is never stored or sent back. */
  displayName: string | null
  /** Number of virtual processors, or null when the platform does not say. */
  cpuCores: number | null
  /** Memory in bytes, or null when the platform does not say. */
  memoryBytes: number | null
  /** Disk size in bytes, or null when the platform does not say. */
  diskBytes: number | null
}

/** A location a virtual server platform can create a server in (`GET /admin/servers/{id}/virtual-server/locations`). */
export interface VirtualServerLocationDto {
  /** The location id exactly as the platform knows it. */
  id: string
  /** The display name the platform gives the location. */
  name: string
  /** ISO 3166-1 alpha-2 country code, or null when the platform does not say. */
  countryCode: string | null
  /** City, or null when the platform does not say. */
  city: string | null
  /** Names of the plans that can be created there, or null when the platform does not say (every plan). */
  availablePlans: string[] | null
}

/** An operating system image a virtual server platform offers (`GET /admin/servers/{id}/virtual-server/images`). */
export interface VirtualServerImageDto {
  /** The platform's id of the image, which a product stores. */
  id: string
  /** The name shown to the admin. */
  name: string
}

/** One line of the comparison of a platform's servers with the host's services (`GET /admin/servers/{id}/virtual-server/remote-servers`). */
export interface VirtualServerReconciliationRowDto {
  /** How the server and the service stand to each other. */
  state: VirtualServerLinkState
  /** The reference the platform lists the server under, which the service stores. */
  provisioningRef: string
  /** The server's name on the platform, or null when the platform does not say or does not hold it. */
  name: string | null
  /** The server's status on the platform, or null when the platform does not hold it. */
  status: VirtualServerRemoteStatus | null
  /** The server's plan on the platform, or null when unknown. */
  plan: string | null
  /** The service that points at the server, or null when none does. */
  serviceId: number | null
}

/** Closed set of account distribution strategies of a server group. */
export const ServerFillType = {
  /** New accounts go to the least full server. */
  LeastFull: 'LeastFull',
  /** The active server is filled before the next one is used. */
  FillUntilFull: 'FillUntilFull',
} as const

/** Account distribution strategy for a server group. */
export type ServerFillType = (typeof ServerFillType)[keyof typeof ServerFillType]

/** Closed set of the last known connection states of a server, used by the list filter. */
export const ServerState = {
  /** The last connection test succeeded. */
  Online: 'online',
  /** The last connection test failed. */
  Offline: 'offline',
  /** The server has never been tested. */
  Untested: 'untested',
} as const

/** One of the {@link ServerState} values. */
export type ServerState = (typeof ServerState)[keyof typeof ServerState]

/** Closed set of the states a group of servers stands in together, shown where one badge stands for several servers. */
export const ServersGroupState = {
  /** At least one server is online and none is offline. */
  Online: 'online',
  /** Some servers are online and some are offline. */
  Partial: 'partial',
  /** Every tested server is offline. */
  Offline: 'offline',
  /** No server has been tested. */
  Untested: 'untested',
} as const

/** One of the {@link ServersGroupState} values. */
export type ServersGroupState = (typeof ServersGroupState)[keyof typeof ServersGroupState]

/** Where and how a server's API is reached. */
export interface ServerEndpoint {
  /** Hostname or IP used for API access. */
  hostname: string
  /** Primary public IP address, or null. */
  ipAddress: string | null
  /** Additional assigned IPs (newline-separated), or null. */
  assignedIpAddresses: string | null
  /** Whether SSL is used for API connections. */
  useSSL: boolean
  /** Whether the self signed certificate of the server's API is trusted, for this server's host name only. */
  acceptsSelfSignedCertificate: boolean
  /**
   * Address the panel's API is dialled at when it does not answer at the hostname, a panel whose
   * API port is reachable only on a private or VPN address, for example. Null or blank keeps the
   * hostname; the hostname still builds the client-facing panel URL.
   */
  apiHost: string | null
}

/** Account capacity of a server and whether it takes new accounts. */
export interface ServerLimits {
  /** Account capacity limit, or null for unlimited. */
  maxAccounts: number | null
  /** Whether this is the default server for the module. */
  isDefault: boolean
  /** Whether this server is disabled. */
  isDisabled: boolean
}

/** Where a server is hosted and what it costs. */
export interface ServerHosting {
  /** Datacenter or NOC provider name, or null. */
  datacenter: string | null
  /** Status page URL, or null. */
  serverStatusAddress: string | null
  /** Secure address clients open the webmail at, or null when no webmail link is offered. */
  webmailAddress: string | null
  /** Monthly cost in USD. */
  monthlyCost: number
}

/** The five nameservers (hostname and IP each) a server's accounts are delegated to. */
export interface ServerNameServers {
  /** Primary nameserver hostname. */
  ns1Hostname: string | null
  /** Primary nameserver IP. */
  ns1Ip: string | null
  /** Secondary nameserver hostname. */
  ns2Hostname: string | null
  /** Secondary nameserver IP. */
  ns2Ip: string | null
  /** Third nameserver hostname. */
  ns3Hostname: string | null
  /** Third nameserver IP. */
  ns3Ip: string | null
  /** Fourth nameserver hostname. */
  ns4Hostname: string | null
  /** Fourth nameserver IP. */
  ns4Ip: string | null
  /** Fifth nameserver hostname. */
  ns5Hostname: string | null
  /** Fifth nameserver IP. */
  ns5Ip: string | null
}

/** Which secrets are stored for a server; the secrets themselves are never sent. */
export interface ServerCredentialStatus {
  /** Whether an API password is stored. */
  hasPassword: boolean
  /** Whether an API token is stored. */
  hasApiToken: boolean
  /** Whether an access hash is stored. */
  hasAccessHash: boolean
}

/** The secrets sent when saving a server; null keeps the stored value. */
export interface ServerCredentials {
  /** API password, or null to keep the stored one. */
  password: string | null
  /** API token, or null to keep the stored one. */
  apiToken: string | null
  /** Access hash, or null to keep the stored one. */
  accessHash: string | null
}

/** Which stored secrets a save removes; a clear wins over a value sent alongside it. */
export interface ServerCredentialClears {
  /** Remove the stored API password. */
  password: boolean
  /** Remove the stored API token. */
  apiToken: boolean
  /** Remove the stored access hash. */
  accessHash: boolean
}

/** What the active services provisioned on a server renew for, as the server list reports it. */
export interface ServerUsage {
  /** How many active services are provisioned on the server. */
  activeServices: number
  /** What those services renew for each month, in {@link ServerUsage.currency}. */
  monthlyRevenue: number
  /** ISO 4217 code of the base currency the revenue is converted to. */
  currency: string
}

/** DTO for a single provisioning server. */
export interface ServerDto {
  /** Unique server identifier. */
  id: number
  /** Display name. */
  name: string
  /** Where and how the server's API is reached. */
  endpoint: ServerEndpoint
  /** Control panel module id: a built in one or one an installed plugin declares. */
  module: string
  /** API username. */
  username: string
  /** Account capacity and whether the server takes new accounts. */
  limits: ServerLimits
  /** Datacenter, status page and monthly cost. */
  hosting: ServerHosting
  /** Nameservers the server's accounts are delegated to. */
  nameServers: ServerNameServers
  /** ID of the assigned group, or null. */
  serverGroupId: number | null
  /** Name of the assigned group, or null. */
  serverGroupName: string | null
  /** UTC creation timestamp. */
  createdAt: string
  /** Whether the last connection test succeeded, or null if never tested. */
  isOnline: boolean | null
  /** UTC timestamp of the last connection test, or null if never tested. */
  lastTestedAt: string | null
  /** Account count from the last test, or null if unknown. */
  accountsCount: number | null
  /** Which secrets are stored. */
  credentials: ServerCredentialStatus
  /** What the active services on the server renew for; read by the server list only, null where a server is shown inside its group. */
  usage: ServerUsage | null
}

/**
 * A server as a picker or a summary reads it: no credential, name server or hosting detail. The whole set comes from one
 * unpaged request, so a screen that chooses a server or sums up every server never pages through the list. It is the server
 * brief (id, name, host name and address, flat as `ServerBriefDto` sends them) plus the state and capacity; the nested `endpoint` of
 * {@link ServerDto} stays on the detail, because a picker has no use for the SSL flag and the assigned addresses.
 */
export interface ServerOptionDto {
  /** Unique server identifier. */
  id: number
  /** Display name. */
  name: string
  /** Hostname or IP used for API access. */
  hostname: string
  /** Primary public IP address, or null. */
  ipAddress: string | null
  /** Whether the last connection test succeeded, or null if never tested. */
  isOnline: boolean | null
  /** ISO 8601 timestamp of the last connection test, or null if never tested. */
  lastTestedAt: string | null
  /** Account count from the last test, or null if unknown. */
  accountsCount: number | null
  /** Account capacity and whether the server takes new accounts. */
  limits: ServerLimits
}

/** What narrows the server list: the search text, the module and the last known state; each member left out means no narrowing. */
export interface ServerListFilters {
  /** Text the name, hostname or IP address must contain; empty for none. */
  search?: string
  /** Keep only the servers that run this control panel module (an id, matched ignoring case). */
  module?: string
  /** Keep only the servers in this last known connection state. */
  state?: ServerState
}

/** Filter and paging of the server list. */
export interface ServerListQuery extends ServerListFilters {
  /** Page, 1-based. */
  page: number
  /** Items per page. */
  pageSize: number
}

/** Result of a server connection test. */
export interface TestConnectionResultDto {
  /** Whether the connection succeeded. */
  connected: boolean
  /** Total accounts on the server, or null if unavailable. */
  accountsCount: number | null
  /** Server software version, or null. */
  version: string | null
  /** Error code naming why the connection failed (the code an error response carries), or null when it connected. */
  errorCode: string | null
  /** Error message if connection failed, in the request language, or null. */
  errorMessage: string | null
  /** UTC timestamp of the test. */
  testedAt: string
}

/** DTO for a server group including its assigned servers. */
export interface ServerGroupDto {
  /** Unique group identifier. */
  id: number
  /** Display name. */
  name: string
  /** Fill type string. */
  fillType: ServerFillType
  /** Servers assigned to this group. */
  servers: ServerDto[]
  /** UTC creation timestamp. */
  createdAt: string
}

/** Payload for creating or updating a server. */
export interface ServerPayload {
  /** Display name. */
  name: string
  /** Where and how the server's API is reached. */
  endpoint: ServerEndpoint
  /** Control panel module id: a built in one or one an installed plugin declares. */
  module: string
  /** API username. */
  username: string
  /** API secrets; null members keep the stored ones. */
  credentials: ServerCredentials
  /** Stored secrets to remove on update. */
  clears: ServerCredentialClears
  /** Account capacity and whether the server takes new accounts. */
  limits: ServerLimits
  /** Datacenter, status page and monthly cost. */
  hosting: ServerHosting
  /** Nameservers the server's accounts are delegated to. */
  nameServers: ServerNameServers
  /** Values of the per-server fields the module's plugin declares, by key; a blank value keeps the stored one. */
  pluginSettings: Record<string, string>
  /** Keys of per-server plugin fields whose stored value is removed. */
  clearedPluginSettings: string[]
}

/** The input a per-server plugin field takes; the values are the API's names. */
export const ServerPluginSettingKind = {
  Text: 'Text',
  Url: 'Url',
  Select: 'Select',
  Secret: 'Secret',
  Number: 'Number',
  Boolean: 'Boolean',
  Textarea: 'Textarea',
} as const

/** One of the per-server plugin field kinds. */
export type ServerPluginSettingKind = (typeof ServerPluginSettingKind)[keyof typeof ServerPluginSettingKind]

/** One per-server field a module's plugin declares, with its texts in the admin's language. */
export interface ServerPluginSettingField {
  /** Key the value is stored under. */
  key: string
  /** Field label. */
  label: string
  /** Help text, or null. */
  description: string | null
  /** Placeholder, or null. */
  placeholder: string | null
  /** Input the field takes. */
  kind: ServerPluginSettingKind
  /** Whether a value is required. */
  required: boolean
  /** Lowest number allowed, or null. */
  min: number | null
  /** Highest number allowed, or null. */
  max: number | null
  /** Choices of a select field. */
  options: { value: string, label: string }[]
}

/** A per-server plugin field and what the server has saved for it; a secret's value never comes back. */
export interface ServerPluginSettingDto {
  /** The field. */
  field: ServerPluginSettingField
  /** Saved value, or null when none is saved or the field is a secret. */
  value: string | null
  /** Whether a value is saved. */
  hasValue: boolean
}

/** Payload for creating or updating a server group. */
export interface ServerGroupPayload {
  /** Display name. */
  name: string
  /** Fill strategy. */
  fillType: ServerFillType
  /** IDs of servers assigned to this group. */
  serverIds: number[]
}

/** Human-readable labels for each module the host itself knows, resolved in the operator's language on each read. */
export const MODULE_LABELS: Record<ServerModule, string> = {
  get Linux() { return translate('servers.module.linux') },
}

/**
 * The label of a control panel module.
 *
 * @param module - The module id of a server.
 * @returns The host's label for a module it knows, a localised "unavailable" sentence carrying the id for one no declared option serves (a plugin that was removed).
 */
export const moduleLabel = (module: string): string =>
  (Object.values(ServerModule) as string[]).includes(module) ? MODULE_LABELS[module as ServerModule] : translate('servers.module.unknown', { id: module })

/**
 * The label of a module option: the plugin's own name for a plugin module, the host's label for a built in one.
 *
 * @param option - The module option the API declares.
 * @returns The name to show.
 */
export const moduleOptionLabel = (option: ServerModuleOptionDto): string =>
  option.source === ServerModuleSource.Plugin ? option.name : moduleLabel(option.id)

/**
 * The name of the module a server is stored with, looked up among the declared options so a plugin module reads by its name.
 *
 * @param module - The module id of a server.
 * @param options - The module options the API declares.
 * @returns The option's name; the host's label (the unavailable sentence for an unknown one) when no option serves the module.
 */
export const moduleNameOf = (module: string, options: readonly ServerModuleOptionDto[]): string => {
  const option = options.find(candidate => candidate.id.toLowerCase() === module.toLowerCase())
  return option === undefined ? moduleLabel(module) : moduleOptionLabel(option)
}

/** Human-readable labels for fill types, resolved in the operator's language on each read. */
export const FILL_TYPE_LABELS: Record<ServerFillType, string> = {
  get LeastFull() { return translate('servers.fillType.leastFull') },
  get FillUntilFull() { return translate('servers.fillType.fillUntilFull') },
}

/** Result of one connection test, as shown on the server's card. */
export interface ServerTestOutcome {
  /** Whether the server answered. */
  ok: boolean
  /** The sentence to show: the summary on success, the server's reason otherwise. */
  message: string
}
