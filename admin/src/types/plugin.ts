import type { ServerOptionDto } from '@/types/server'

/** Closed set of plugin types a manifest declares; the strings are the API's enum names. */
export const PluginType = {
  /** Hosting and server provisioning through a hosting panel. */
  Provisioning: 'Provisioning',
  /** Payment gateway. */
  Payment: 'Payment',
  /** Domain registrar. */
  Registrar: 'Registrar',
  /** Decides which client a signed-in person acts for; at most one is enabled. */
  Identity: 'Identity',
  /** Delivers digital products after an invoice is paid. */
  Fulfilment: 'Fulfilment',
  /** A background worker the server starts and stops with itself. */
  Hosted: 'Hosted',
} as const

/** One of the {@link PluginType} values. */
export type PluginType = (typeof PluginType)[keyof typeof PluginType]

/** Closed set of load statuses a listed plugin has; the strings are the API's enum names. */
export const PluginStatus = {
  /** The plugin passed every rule and was loaded (or waits for a restart to load). */
  Loaded: 'Loaded',
  /** The plugin broke a manifest rule, so the host skipped it; it is listed so it can be fixed or removed. */
  Refused: 'Refused',
  /** The package is gone but the plugin's stored data is still kept; the operator can purge it. */
  Removed: 'Removed',
} as const

/** One of the {@link PluginStatus} values. */
export type PluginStatus = (typeof PluginStatus)[keyof typeof PluginStatus]

/** Closed set of manifest rules a refused plugin names; the strings are the API's `PluginManifestRule` names. */
export const PluginManifestRule = {
  /** The manifest version is not one this host reads. */
  ManifestVersionUnknown: 'ManifestVersionUnknown',
  /** The plugin assembly was built against an older SDK major version. */
  SdkAssemblyOutdated: 'SdkAssemblyOutdated',
  /** A client entry names an unknown permission. */
  PermissionUnknown: 'PermissionUnknown',
  /** An admin entry declares a permission. */
  AdminPermissionDeclared: 'AdminPermissionDeclared',
  /** A route path is not valid. */
  RoutePathInvalid: 'RoutePathInvalid',
  /** The same method and path is declared twice. */
  RouteDuplicate: 'RouteDuplicate',
  /** A text key is missing from the English texts. */
  LabelKeyMissing: 'LabelKeyMissing',
  /** A slot entry names a slot the host does not offer. */
  SlotUnknown: 'SlotUnknown',
  /** A slot entry asks for a context key its slot does not offer. */
  SlotContextKeyNotOffered: 'SlotContextKeyNotOffered',
  /** A file in the plugin folder could not be read. */
  AssemblyUnreadable: 'AssemblyUnreadable',
  /** The manifest's `sdkPackageVersion` is not a valid semantic version. */
  SdkPackageVersionInvalid: 'SdkPackageVersionInvalid',
  /** The manifest's `minHostVersion` is missing or below the first host release that ships the SDK the plugin was built on. */
  MinHostVersionBelowSdk: 'MinHostVersionBelowSdk',
  /** The plugin was built on a newer SDK than this host ships, so its assembly cannot load here. */
  SdkNewerThanHost: 'SdkNewerThanHost',
  /** The plugin is installed and its manifest is accepted, but its assembly failed to load; the detail is the load error. */
  AssemblyLoadFailed: 'AssemblyLoadFailed',
  /** A slot widget id is not valid. */
  SlotWidgetIdInvalid: 'SlotWidgetIdInvalid',
  /** The same widget id is declared twice for one slot. */
  SlotWidgetDuplicate: 'SlotWidgetDuplicate',
  /** The manifest id is not a valid plugin id. */
  PluginIdInvalid: 'PluginIdInvalid',
  /** A plugin that is not an app plugin declares routes, pages or slots without the endpoints capability. */
  EndpointsNotDeclared: 'EndpointsNotDeclared',
  /** The manifest names a capability the server does not know or the plugin type may not carry. */
  CapabilityNotAllowed: 'CapabilityNotAllowed',
} as const

/** One of the {@link PluginManifestRule} values. */
export type PluginManifestRule = (typeof PluginManifestRule)[keyof typeof PluginManifestRule]

/** Error codes (`type` of the problem body) the plugin screens branch on. */
export const PluginErrorCode = {
  /** An upload is older than the installed version and was not forced. */
  DowngradeRefused: 'PLUGIN_DOWNGRADE_REFUSED',
  /** The plugin registry is switched off on this server; the Browse tab is hidden. */
  RegistryDisabled: 'PLUGIN_REGISTRY_DISABLED',
  /** The registry lists no such plugin (or version); on the details page it is a not-found state, not a failure. */
  RegistryPluginNotFound: 'PLUGIN_REGISTRY_PLUGIN_NOT_FOUND',
  /** The registry wants a licence key for this plugin and the server has none; the details page then offers the key card. */
  RegistryLicenceRequired: 'PLUGIN_REGISTRY_LICENCE_REQUIRED',
  /** The registry refused the licence key the server holds; the details page then offers the key card. */
  RegistryLicenceInvalid: 'PLUGIN_REGISTRY_LICENCE_INVALID',
  /** No page the operator may open answers the address: unknown, unavailable or switched off alike. */
  PageNotFound: 'PLUGIN_PAGE_NOT_FOUND',
} as const

/** One of the {@link PluginErrorCode} values. */
export type PluginErrorCode = (typeof PluginErrorCode)[keyof typeof PluginErrorCode]

/** Closed set of capabilities a manifest may declare; the strings are the SDK's `PluginCapabilities` names. A guard test keeps it equal to the SDK's list and every member labelled in every locale. */
export const PluginCapability = {
  /** A payment plugin that can charge a saved card or account. */
  StoredCredentials: 'storedCredentials',
  /** A payment plugin that completes a payment from the request the payer returns with (a browser step). */
  PaymentReturn: 'paymentReturn',
  /** A plugin of any type that also answers routes and adds pages, menus and slots. */
  Endpoints: 'endpoints',
  /** A plugin of any type that also calculates the tax of an invoice. */
  Tax: 'tax',
  /** A plugin of any type that also receives the billing events and keeps an external accounting system in step. */
  AccountingSync: 'accountingSync',
  /** A plugin of any type that also delivers what paid, refunded and lapsed digital invoices bought. */
  Fulfilment: 'fulfilment',
  /** A plugin of any type that also rates the fraud risk of a registration or an order before it is created. */
  FraudScoring: 'fraudScoring',
  /** A provisioning plugin that runs the account operations of a hosting control panel. */
  ProvisioningPanel: 'provisioningPanel',
  /** A panel plugin that tells how a client signs in to an account. */
  ProvisioningPanelLogin: 'provisioningPanelLogin',
  /** A panel plugin that lists the packages a server offers. */
  ProvisioningPanelPackages: 'provisioningPanelPackages',
  /** A panel plugin that reads one account by its reference. */
  ProvisioningPanelAccount: 'provisioningPanelAccount',
  /** A panel plugin that tells whether the panel would take a user name and a domain, so the host refuses one when it is saved. */
  ProvisioningPanelAccountRules: 'provisioningPanelAccountRules',
  /** A panel plugin that creates and lists reseller accounts. */
  ProvisioningPanelReseller: 'provisioningPanelReseller',
  /** A panel plugin that reinstalls an account from its package. */
  ProvisioningPanelReinstall: 'provisioningPanelReinstall',
  /** A provisioning plugin that runs the operations of a certificate authority. */
  Certificate: 'certificate',
  /** A certificate plugin whose authority can revoke an issued certificate. */
  CertificateRevoke: 'certificateRevoke',
  /** A provisioning plugin that runs the operations of a software licence vendor. */
  Licence: 'licence',
  /** A provisioning plugin that runs the operations of a virtual server or cloud platform. */
  VirtualServer: 'virtualServer',
  /** A virtual server plugin that lists the servers a platform holds. */
  VirtualServerList: 'virtualServerList',
  /** A virtual server plugin that lists the locations a server can be created in. */
  VirtualServerLocations: 'virtualServerLocations',
  /** A virtual server plugin that offers a hard power off next to the graceful stop. */
  VirtualServerPowerOff: 'virtualServerPowerOff',
  /** A virtual server plugin whose platform may remove a terminated server only at a later date. */
  VirtualServerScheduledTerminate: 'virtualServerScheduledTerminate',
  /** A virtual server plugin that manages snapshots. */
  VirtualServerSnapshots: 'virtualServerSnapshots',
  /** A virtual server plugin that manages backups. */
  VirtualServerBackups: 'virtualServerBackups',
  /** A virtual server plugin that manages firewall rules. */
  VirtualServerFirewall: 'virtualServerFirewall',
  /** A virtual server plugin that opens a console session. */
  VirtualServerConsole: 'virtualServerConsole',
  /** A virtual server plugin that needs an SSH public key on every create. */
  VirtualServerSshKeyRequired: 'virtualServerSshKeyRequired',
  /** A registrar plugin that runs the domain operations. */
  RegistrarOperations: 'registrarOperations',
  /** A registrar plugin that manages e-mail forwarding. */
  RegistrarEmailForwarding: 'registrarEmailForwarding',
  /** A registrar plugin that switches DNS management. */
  RegistrarDnsManagement: 'registrarDnsManagement',
  /** A registrar plugin that looks up WHOIS. */
  RegistrarWhois: 'registrarWhois',
  /** A registrar plugin that manages child nameserver hosts. */
  RegistrarChildNameservers: 'registrarChildNameservers',
  /** A registrar plugin that manages DNSSEC records. */
  RegistrarDnssec: 'registrarDnssec',
  /** A registrar plugin that restores a domain from redemption. */
  RegistrarRestore: 'registrarRestore',
  /** A registrar plugin that lists the domains of an account, for import. */
  RegistrarDomainList: 'registrarDomainList',
  /** A registrar plugin that suggests domain names. */
  RegistrarSuggestions: 'registrarSuggestions',
  /** A registrar plugin that reads the account balance. */
  RegistrarBalance: 'registrarBalance',
  /** A plugin of any type that also signs clients in with an external identity provider. */
  SignIn: 'signIn',
  /** A plugin of any type that also receives the business events staff chose for it, as a notification channel. */
  NotificationChannel: 'notificationChannel',
} as const

/** One of the {@link PluginCapability} values. */
export type PluginCapability = (typeof PluginCapability)[keyof typeof PluginCapability]

/** Closed set of kinds of access a manifest may ask for; the strings are the SDK's `PluginHostAccess` names. */
export const PluginHostAccess = {
  /** Runs commands on the client's hosting account over SSH. */
  Ssh: 'ssh',
  /** Manages the websites of the client's hosting service. */
  Websites: 'websites',
  /** Manages the databases of the client's hosting service. */
  Databases: 'databases',
  /** Reads the server connection of the client's own service, including the stored panel credentials. */
  ServiceConnection: 'serviceConnection',
  /** Sells one-off products the plugin owns through the checkout; it reaches the catalogue, not a client's hosting. */
  Sales: 'sales',
} as const

/** One of the {@link PluginHostAccess} values. */
export type PluginHostAccess = (typeof PluginHostAccess)[keyof typeof PluginHostAccess]

/** Closed set of places an installed plugin package came from; the strings are the API's `PluginSource` names. */
export const PluginSource = {
  /** The plugin ships with the server build. */
  BuiltIn: 'BuiltIn',
  /** An administrator uploaded the package file. */
  Uploaded: 'Uploaded',
  /** The package was fetched from the plugin registry. */
  Registry: 'Registry',
} as const

/** One of the {@link PluginSource} values. */
export type PluginSource = (typeof PluginSource)[keyof typeof PluginSource]

/** Closed set of who vouched for a package with a signature; the strings are the API's `PluginSigner` names. */
export const PluginSigner = {
  /** No valid signature by a trusted key; the server's policy admitted the package. */
  Unsigned: 'Unsigned',
  /** Signed by one of the maintainers' keys shipped with the server. */
  VerifiedPublisher: 'VerifiedPublisher',
  /** Signed by a key the operator added to the server's configuration. */
  OwnKey: 'OwnKey',
} as const

/** One of the {@link PluginSigner} values. */
export type PluginSigner = (typeof PluginSigner)[keyof typeof PluginSigner]

/** What an uploaded plugin ZIP asks for before it is installed (POST /api/admin/plugins/inspect). */
export interface PluginPackagePreviewDto {
  /** Plugin id from plugin.json. */
  id: string
  /** Display name. */
  name: string
  /** The package's version. */
  version: string
  /** Author name or organisation. */
  author: string
  /** Short description. */
  description: string
  /** The kinds of access to a client's hosting the plugin asks for, in manifest order; empty when none. */
  hostAccess: PluginHostAccess[]
  /** The capabilities the plugin declares, in manifest order; empty when none. */
  capabilities: PluginCapability[]
  /** Release notes of this version as plain text, null when the manifest has none. */
  changelog: string | null
  /** Lowest server version the plugin runs on, null for no lower bound. */
  minHostVersion: string | null
  /** Highest server version the plugin runs on, null for no upper bound. */
  maxHostVersion: string | null
  /** The version this server runs, the one the range is compared with. */
  hostVersion: string
  /** The plugin SDK version the package was built on (`sdkPackageVersion` of the manifest), null or absent when it names none. */
  sdkPackageVersion?: string | null
  /** Whether this server's version is inside the range; the install is refused otherwise. */
  compatible: boolean
}

/** Summary of one installed plugin returned by GET /api/admin/plugins. */
export interface PluginListItemDto {
  /** Unique plugin identifier, the `id` field of plugin.json. */
  id: string
  /** Human-readable display name. */
  name: string
  /** Semver version string (e.g. "1.0.0"). */
  version: string
  /** Author name or organisation. */
  author: string
  /** Short description shown in the plugin card. */
  description: string
  /** Plugin type in lower case: "provisioning" | "payment" | "registrar" | "identity" | "fulfilment" | "hosted" | "app". */
  type: string
  /** Display category label (e.g. "Hosting / Provisioning"). */
  category: string
  /** Hex colour for the plugin logo block (e.g. "#1a73e8"). */
  color: string
  /** Address of the plugin's icon (GET /api/admin/plugins/{id}/icon), null when the plugin ships none. */
  iconUrl: string | null
  /** Whether the DLL was successfully loaded at the last startup. */
  isLoaded: boolean
  /** Whether the plugin ships with the server build; a built-in plugin cannot be removed. */
  isBuiltIn: boolean
  /** Whether the plugin's enabled switch is on, the same flag its settings screen shows; a loaded plugin that is switched off does nothing. */
  isEnabled: boolean
  /** Whether the row is a loaded plugin, one refused at startup (never enabled) or a removed plugin whose data is kept. */
  status: PluginStatus
  /** The manifest rule a refused plugin broke, null for a loaded one. */
  refusedRule: PluginManifestRule | null
  /** The server's detail of the broken rule (the offending value), null for a loaded plugin. */
  refusedDetail: string | null
  /** Version of a newer upload staged to replace the running one at the next restart, null when none. */
  stagedVersion: string | null
  /** The last change the host applied or failed to apply to this plugin, null when none was recorded. */
  lastChange?: PluginLastChangeDto | null
  /** The capabilities the manifest declares, in manifest order; empty when it declares none. */
  capabilities: PluginCapability[]
  /** The kinds of access to a client's hosting the manifest asks for; empty when none or for a refused or removed row. */
  hostAccess?: PluginHostAccess[] | null
  /** Release notes of the installed version, null when none. */
  changelog?: string | null
  /** Lowest server version the plugin runs on, null for no lower bound. */
  minHostVersion?: string | null
  /** Highest server version the plugin runs on, null for no upper bound. */
  maxHostVersion?: string | null
  /** The plugin SDK version the installed package was built on (`sdkPackageVersion` of the manifest), null or absent when it names none. */
  sdkPackageVersion?: string | null
  /** Where the package came from; null for a plugin installed before installs were recorded and for a refused or removed row. */
  source?: PluginSource | null
  /** ISO 8601 moment the plugin was first installed, null when no install was recorded. */
  installedAt?: string | null
  /** ISO 8601 moment a package last replaced the first one (an upgrade runs after a restart), null while none has. */
  updatedAt?: string | null
  /** Display name of the administrator who installed the plugin, null when unknown. */
  installedBy?: string | null
  /** Who vouched for the latest accepted package, null when no install was recorded. */
  signer?: PluginSigner | null
  /** Id of the key that signed the latest accepted package, null when it is unsigned or not recorded. */
  signerKeyId?: string | null
  /** Size of the latest accepted archive in bytes, null when no install was recorded. */
  packageSizeBytes?: number | null
  /** Lower-case hex SHA-256 of the latest accepted archive, null when no install was recorded. */
  packageSha256?: string | null
}

/** Closed set of results a plugin change ends in; the strings are the API's enum names. */
export enum PluginChangeResult {
  /** The new version loaded and runs. */
  Applied = 'Applied',
  /** The new version failed to load; the host kept or restored the previous one. */
  Failed = 'Failed',
}

/** The last change the host made to one plugin (the `lastChange` of a list item). */
export interface PluginLastChangeDto {
  /** Id of the plugin the change belongs to. */
  pluginId: string
  /** Version the plugin ran before the change, null for a first install. */
  fromVersion: string | null
  /** Version the change tried to run. */
  toVersion: string
  /** How the change ended. */
  result: PluginChangeResult
  /** The reason a failed change gave, null when it applied. */
  error: string | null
  /** Version the host restored after a failed change, null when none was restored. */
  restoredVersion: string | null
  /** ISO 8601 moment the change ended. */
  at: string
}

/** Result returned by install and remove plugin operations. */
export interface PluginActionResultDto {
  /** True when files changed and a server restart is required for the change to take effect. */
  requiresRestart: boolean
  /** Version of an upgrade (or forced downgrade) staged for the next restart, null for every other result. */
  stagedVersion?: string | null
  /** True when the host loaded the change into the running server, so no restart is needed for it. */
  reloaded: boolean
  /** True when the host already started its own restart to apply the change; the panel only waits for it (requiresRestart is true as well). */
  restarting: boolean
}

/** One slot widget a plugin declares, with the products the operator bound it to (GET /api/admin/plugins/{pluginId}/slot-widgets). */
export interface PluginSlotWidgetBindingDto {
  /** Id of the slot the widget sits in, such as `admin.service.panels`. */
  slotId: string
  /** Widget id, unique within the plugin. */
  widgetId: string
  /** Widget title in the request's language, null when the widget has none. */
  title: string | null
  /** Product ids the plugin's manifest binds the widget to; empty means every service. */
  manifestProductIds: number[]
  /** Product ids the operator bound the widget to; when not empty they replace the manifest ids, empty means the manifest applies. */
  productIds: number[]
  /** True when the operator bound the widget at all; then the operator binding decides, even when every bound product was deleted (productIds empty, the widget shows nowhere). */
  isBound: boolean
}

/** The servers a panel plugin serves (GET /api/admin/plugins/{pluginId}/servers). */
export interface PluginServersDto {
  /** The server modules the plugin declares; empty for a plugin that serves none. */
  modules: string[]
  /** The servers stored on one of those modules, by name; empty when none is. */
  servers: ServerOptionDto[]
}

/** Body of PUT /api/admin/plugins/{pluginId}/slot-widgets/{slotId}/{widgetId}: the new binding of one widget. */
export interface SavePluginSlotWidgetProductsBody {
  /** Product ids to bind the widget to; empty clears the operator binding. */
  productIds: number[]
}

/** Closed set of the page's tabs; the strings are the tab values kept in the address. */
export const PluginsTab = {
  /** The installed plugins. */
  Installed: 'installed',
  /** The registry browser. */
  Browse: 'browse',
  /** What applies to every plugin: the signature policy and the data removed plugins kept. */
  Settings: 'settings',
} as const

/** One of the {@link PluginsTab} values. */
export type PluginsTab = (typeof PluginsTab)[keyof typeof PluginsTab]

/** Closed set of registry categories; the strings are the API's enum names. */
export const PluginCategory = {
  /** Payment gateway. */
  Payment: 'Payment',
  /** Hosting and server provisioning through a hosting panel. */
  Provisioning: 'Provisioning',
  /** Domain registrar. */
  Registrar: 'Registrar',
  /** An app plugin that adds its own pages and routes. */
  App: 'App',
  /** Anything that fits no other category. */
  Other: 'Other',
} as const

/** One of the {@link PluginCategory} values. */
export type PluginCategory = (typeof PluginCategory)[keyof typeof PluginCategory]

/** The registry filter's "every category" choice: the empty string, which the query leaves out. */
export const PluginCategoryAll = '' as const

/** What the category filter holds: one category, or {@link PluginCategoryAll}. */
export type PluginCategoryFilter = PluginCategory | typeof PluginCategoryAll

/** Closed set of prices a registry listing declares; the strings are the API's enum names. */
export const PluginPricing = {
  /** Free to install and use. */
  Free: 'Free',
  /** The publisher charges for it. */
  Paid: 'Paid',
  /** Offered by the publisher to chosen customers only. */
  Private: 'Private',
} as const

/** One of the {@link PluginPricing} values. */
export type PluginPricing = (typeof PluginPricing)[keyof typeof PluginPricing]

/** Closed set of values of the `plugins.registry_trust` setting; the strings are the stored values. */
export const PluginRegistryTrust = {
  /** Only publishers the registry has verified may be installed. */
  VerifiedOnly: 'VerifiedOnly',
  /** Any publisher the registry lists may be installed. */
  AnyRegistryPublisher: 'AnyRegistryPublisher',
  /** Only packages signed with a key the operator trusts may be installed. */
  OwnKeysOnly: 'OwnKeysOnly',
} as const

/** One of the {@link PluginRegistryTrust} values. */
export type PluginRegistryTrust = (typeof PluginRegistryTrust)[keyof typeof PluginRegistryTrust]

/** Closed set of where a registry plugin's package can be obtained from; the strings are the server's names. */
export const PluginRegistryDistribution = {
  /** Offered to everyone. */
  Download: 'Download',
  /** Offered only to an installation the registry has verified; asked for with signed requests. */
  HostOnly: 'HostOnly',
} as const

/** One of the {@link PluginRegistryDistribution} values. */
export type PluginRegistryDistribution = (typeof PluginRegistryDistribution)[keyof typeof PluginRegistryDistribution]

/** Closed set of who publishes a registry plugin; the strings are the server's names. */
export const PluginPublisherKind = {
  /** One person publishes the plugin. */
  Personal: 'Personal',
  /** An organization publishes the plugin. */
  Organization: 'Organization',
} as const

/** One of the {@link PluginPublisherKind} values. */
export type PluginPublisherKind = (typeof PluginPublisherKind)[keyof typeof PluginPublisherKind]

/** Closed set of where this server stands with the plugin registry; the strings are the server's names. */
export const RegistryInstanceState = {
  /** Nothing was registered yet. */
  NotRegistered: 'NotRegistered',
  /** Registered; the registry has not confirmed it yet. */
  Pending: 'Pending',
  /** The registry confirmed this server; restricted plugins can be asked for. */
  Verified: 'Verified',
  /** The registry revoked this server. */
  Revoked: 'Revoked',
  /** The last attempt failed. */
  Error: 'Error',
} as const

/** One of the {@link RegistryInstanceState} values. */
export type RegistryInstanceState = (typeof RegistryInstanceState)[keyof typeof RegistryInstanceState]

/** Where this server stands with the plugin registry (GET /api/admin/plugins/registry-instance). Carries nothing secret. */
export interface RegistryInstanceDto {
  /** The registration state. */
  state: RegistryInstanceState
  /** The id the registry gave this server; null before the first registration. */
  instanceId: string | null
  /** The public address told to the registry; null before the first attempt. */
  baseUrl: string | null
  /** Code of the last failure; null when there is none. */
  errorCode: string | null
  /** The finished sentence for the code in the admin's language; null when there is none. */
  message: string | null
  /** When the registry confirmed this server; null until it did. */
  verifiedAt: string | null
  /** When the next automatic attempt is due; null when none waits. */
  nextAttemptAt: string | null
}

/** One plugin listed by the registry (GET /api/admin/plugins/registry). */
export interface PluginRegistryItemDto {
  /** Unique plugin identifier, the `id` field of plugin.json. */
  id: string
  /** Human-readable display name. */
  name: string
  /** Publisher name. */
  author: string
  /** Short description. */
  description: string
  /** Address of the plugin's icon, null when it has none. */
  iconUrl: string | null
  /** Registry category. */
  category: PluginCategory
  /** Newest version the registry offers. */
  latestVersion: string
  /** SDK version the newest version was built against. */
  sdkPackageVersion: string
  /** Whether the registry has verified the publisher. */
  verified: boolean
  /** Whether the plugin is free or paid. */
  pricing: PluginPricing
  /** Whether this server has the plugin installed. */
  installed: boolean
  /** Installed version, null when the plugin is not installed. */
  installedVersion: string | null
  /** Whether the registry offers a newer version than the installed one. */
  updateAvailable: boolean
  /** Whether installing it needs a licence key; absent on older registries, where a paid or private price implies it. */
  requiresLicence?: boolean
  /** Where the package can be obtained from; absent on an older server, which reads as `Download`. */
  distribution?: PluginRegistryDistribution
  /** Whether a person or an organization publishes it; null or absent when the registry does not say. */
  publisherKind?: PluginPublisherKind | null
  /** The plugin's tags without the hash; null or absent when the registry sends none. */
  tags?: string[] | null
  /** Downloads of every version added up; null or absent when the registry does not say. */
  downloads?: number | null
  /** Release notes of the latest version as Markdown; null or absent when the registry sends none. */
  latestChangelog?: string | null
  /** What reviewers think of it; null or absent when nobody has rated it. */
  rating?: PluginRegistryRatingDto | null
}

/** What reviewers think of a registry listing; the `rating` of the listing on the wire. */
export interface PluginRegistryRatingDto {
  /** Average score from 1 to 5; the server drops any other value. */
  average: number
  /** How many reviews the average comes from. */
  count: number
}

/** One page of registry listings. */
export interface PluginRegistryPageDto {
  /** Listings on this page. */
  items: PluginRegistryItemDto[]
  /** Listings matching the filter across all pages. */
  total: number
  /** Listings per page, as the server pages them. */
  pageSize: number
}

/** Filter of the registry browser: the query string parameters of GET /api/admin/plugins/registry. */
export interface PluginRegistryQuery {
  /** Search text; empty for no text filter. */
  search: string
  /** Category filter; empty for every category. */
  category: PluginCategoryFilter
  /** Page, starting at 1. */
  page: number
  /** Plugins per page. */
  pageSize: number
}

/** Body of POST /api/admin/plugins/registry/{id}/install. */
export interface InstallRegistryPluginBody {
  /** Version to install. */
  version: string
  /** True to allow a version older than the installed one. */
  allowDowngrade: boolean
}

/** Closed set of statuses a registry version has; the strings are the API's enum names. */
export const PluginVersionStatus = {
  /** The version is current and may be installed. */
  Published: 'Published',
  /** The publisher advises against it; a replacement may be named. */
  Deprecated: 'Deprecated',
  /** The publisher withdrew it; it must not be installed. */
  Yanked: 'Yanked',
} as const

/** One of the {@link PluginVersionStatus} values. */
export type PluginVersionStatus = (typeof PluginVersionStatus)[keyof typeof PluginVersionStatus]

/** Closed set of the outside links a plugin's details page offers; the strings are the parts of the test ids and locale keys. */
export const LinkKind = {
  /** The documentation. */
  Documentation: 'documentation',
  /** The support page. */
  Support: 'support',
  /** The source repository. */
  Repository: 'repository',
  /** Where to buy a licence. */
  Buy: 'buy',
} as const

/** One of the {@link LinkKind} values. */
export type LinkKind = (typeof LinkKind)[keyof typeof LinkKind]

/** How a listed plugin version stands against the installed one. */
export const VersionRelation = {
  /** No version is installed, so any version is a fresh install. */
  Fresh: 'fresh',
  /** The same version as the installed one. */
  Current: 'current',
  /** Newer than the installed version. */
  Newer: 'newer',
  /** Older than the installed version; installing it is a downgrade. */
  Older: 'older',
} as const

/** One of the {@link VersionRelation} values. */
export type VersionRelation = (typeof VersionRelation)[keyof typeof VersionRelation]

/** Result of one registry or removal action, kept per call so parallel actions never read each other's outcome. */
export interface PluginActionOutcome {
  /** Whether the API accepted the change. */
  ok: boolean
  /** Version the action staged for the next restart, null when it staged nothing. */
  stagedVersion: string | null
  /** Whether the change was applied to the running server without a restart. */
  reloaded: boolean
  /** Whether the host started its own restart to apply the change, so the panel must wait for it. */
  restarting: boolean
  /** The API's own sentence for a refusal, null on success. */
  error: string | null
}

/** One screenshot of a registry version. */
export interface RegistryScreenshotDto {
  /** Address of the image. */
  url: string
  /** Media type of the image. */
  contentType: string
  /** Width in pixels. */
  width: number
  /** Height in pixels. */
  height: number
}

/** One version of a plugin in its registry details. */
export interface RegistryPluginVersionDto {
  /** Version number. */
  version: string
  /** When the publisher released it, an ISO 8601 timestamp. */
  publishedAt: string
  /** Whether it is published, deprecated or yanked. */
  status: PluginVersionStatus
  /** The publisher's reason for a deprecated or yanked version, null otherwise. */
  statusReason: string | null
  /** Version the publisher points to instead, null when none. */
  replacementVersion: string | null
  /** Release notes, null when none. */
  changelog: string | null
  /** Oldest host version it runs on, null when unbounded. */
  minHostVersion: string | null
  /** Newest host version it runs on, null when unbounded. */
  maxHostVersion: string | null
  /** The plugin SDK package version it was built on (`sdkPackageVersion`), empty, null or absent when the registry does not state it. */
  sdkPackageVersion?: string | null
  /** Whether it runs on this host. */
  compatible: boolean
  /** Permissions the version asks for. */
  permissions: string[]
  /** Screenshots of the version. */
  screenshots: RegistryScreenshotDto[]
}

/** Details of one registry plugin (GET /api/admin/plugins/registry/{id}). */
export interface RegistryPluginDetailsDto {
  /** Unique plugin identifier. */
  id: string
  /** Human-readable display name. */
  name: string
  /** Publisher name. */
  author: string
  /** Description. */
  description: string
  /** Address of the plugin's icon, null when it has none. */
  iconUrl: string | null
  /** Registry category. */
  category: PluginCategory
  /** Whether the plugin is free, paid or private. */
  pricing: PluginPricing
  /** Whether the registry has verified the publisher. */
  verified: boolean
  /** Newest version the registry offers. */
  latestVersion: string
  /** Whether this server has the plugin installed. */
  installed: boolean
  /** Installed version, null when not installed. */
  installedVersion: string | null
  /** Version staged for the next restart, null when none. */
  stagedVersion: string | null
  /** Whether the registry offers a newer version than the installed one. */
  updateAvailable: boolean
  /** Whether the plugin needs a licence key to install. */
  requiresLicence: boolean
  /** Whether this server holds a licence key for it. */
  hasLicenceKey: boolean
  /** Where to buy a licence, null when none. */
  buyUrl: string | null
  /** Documentation address, null when none. */
  documentationUrl: string | null
  /** Support address, null when none. */
  supportUrl: string | null
  /** Source repository address, null when none. */
  repositoryUrl: string | null
  /** Licence name of the plugin, null when none. */
  licence: string | null
  /** Every version the registry lists, newest first. */
  versions: RegistryPluginVersionDto[]
}

/** Body of PUT /api/admin/plugins/registry/{id}/licence. */
export interface SaveLicenceKeyBody {
  /** The licence key to store. */
  key: string
}

/** Load state of the details of one registry plugin, kept by plugin id in the store. */
export interface RegistryDetailsState {
  /** The details, null until loaded. */
  details: RegistryPluginDetailsDto | null
  /** True while the details are loading. */
  loading: boolean
  /** Sentence for the last failed load, null when none. */
  error: string | null
  /** Machine-readable code of the last failed load (see {@link PluginErrorCode}), null when it succeeded or gave none. */
  errorCode: string | null
  /** True when the registry answered that it has no such plugin (404 or its not-found code); not a retryable failure. */
  notFound: boolean
}

/** Closed set of the actions the footer of a plugin's card can hold, in the installed list and in the registry. */
export enum PluginCardAction {
  /** Placeholder for the update button while the registry is asked for a newer version. */
  Checking = 'checking',
  /** Installs the plugin from the registry. */
  Install = 'install',
  /** Updates the plugin to the version the registry offers. */
  Update = 'update',
  /** Opens the details page of a plugin that cannot be installed from the card (it needs a licence key). */
  Details = 'details',
  /** Opens the plugin's page. */
  Settings = 'settings',
}

/** Closed set of badges a plugin card can wear; the strings are the parts of the test ids. */
export enum PluginCardBadge {
  /** The plugin is loaded and switched on. */
  Active = 'active',
  /** The plugin is loaded but its enabled switch is off, so it does nothing. */
  Disabled = 'disabled',
  /** The plugin is on disk and waits for a restart to load. */
  PendingRestart = 'pendingRestart',
  /** The host skipped the plugin because it broke a manifest rule. */
  Refused = 'refused',
  /** The plugin is installed but its assembly failed to load, so it does not run; its load error is the refusal detail. */
  LoadFailed = 'loadFailed',
  /** A newer upload is staged to apply at the next restart. */
  Staged = 'staged',
  /** The last change to the plugin failed to load; the host kept or restored the previous version. */
  ChangeFailed = 'changeFailed',
  /** The registry offers a newer version. */
  Update = 'update',
  /** The plugin ships with the server build. */
  BuiltIn = 'builtIn',
}

/** The broken manifest rule a refused plugin's card explains in its notice. */
export interface PluginCardRefusal {
  /** The manifest rule the plugin broke. */
  rule: PluginManifestRule
  /** The server's detail of the rule (the offending value), null when it sent none. */
  detail: string | null
}

/** The failed change a plugin card explains. */
export interface PluginCardFailure {
  /** The reason the change gave, null when it gave none. */
  error: string | null
  /** The version the host restored, null when none. */
  restoredVersion: string | null
}

/** Everything a plugin card shows, whether the plugin is installed or only listed by the registry; the card knows no DTO. */
export interface PluginCardModel {
  /** Unique plugin identifier. */
  id: string
  /** Display name. */
  name: string
  /** Address of the plugin's icon, null when it has none. */
  iconUrl: string | null
  /** Hex colour of the fallback logo block, null for the neutral grey. */
  color: string | null
  /** Whether the registry has verified the publisher. */
  verified: boolean
  /** Publisher name. */
  publisher: string
  /** Category label, already in the operator's language. */
  category: string
  /** Price label, already in the operator's language; empty when the plugin has no price to show. */
  pricingLabel: string
  /** Short description. */
  description: string
  /** Tags without the hash; empty when there are none. */
  tags: string[]
  /** Downloads of every version added up, null when unknown. */
  downloads: number | null
  /** The version to show: the installed one, otherwise the newest the registry offers. */
  version: string
  /** Badges the card wears, in display order. */
  badges: PluginCardBadge[]
  /** Newer registry version the Update badge names, null when none. */
  updateVersion: string | null
  /** Staged version the Staged badge names, null when none. */
  stagedVersion: string | null
  /** The broken rule of a refused plugin, null otherwise. */
  refusal: PluginCardRefusal | null
  /** The failed last change of the plugin, null when its last change did not fail. */
  failedChange: PluginCardFailure | null
}

/** Closed set of the jobs the processing dialog shows; the strings are the parts of the locale keys. */
export enum PluginProcessingStep {
  /** A plugin is being installed. */
  Installing = 'installing',
  /** A plugin is being updated to a newer version. */
  Updating = 'updating',
  /** A plugin is being removed. */
  Removing = 'removing',
  /** A plugin archive is being uploaded and read. */
  Uploading = 'uploading',
  /** The server restarts to apply the staged plugin changes. */
  Restarting = 'restarting',
}

/** Closed set of the step lists the processing dialog walks through, one per kind of job. */
export enum PluginProcessingPlan {
  /** An install or update from the registry: download, verify, stage, apply, loaded. */
  Registry = 'registry',
  /** An install or update from an uploaded archive: upload, verify, stage, apply, loaded. */
  Archive = 'archive',
  /** An archive being uploaded and read before the admin confirms it: the upload alone. */
  ArchiveRead = 'archiveRead',
  /** A removal: remove the files, apply, removed. */
  Removal = 'removal',
  /** A restart the admin asked for: restart, loaded. */
  Restart = 'restart',
}

/** Closed set of the steps the processing dialog lists; the strings are the parts of the locale keys. */
export enum PluginProgressStep {
  /** The archive goes up to the server. */
  Upload = 'upload',
  /** The package comes down from the registry. */
  Download = 'download',
  /** The package is checked: its checksum, its manifest and views, its version rules and its signature. A refusal of any of them fails this step. */
  Verify = 'verify',
  /** The checked package is put in place. */
  Stage = 'stage',
  /** The plugin's files are deleted. */
  Remove = 'remove',
  /** The change is applied; how is not known yet. */
  Apply = 'apply',
  /** The change was applied in the running server, with no restart. */
  Reload = 'reload',
  /** The server restarts to apply the change. */
  Restart = 'restart',
  /** The plugin is loaded and runs. */
  Loaded = 'loaded',
  /** The plugin is gone from the running server. */
  Removed = 'removed',
}

/** Closed set of where a processing job stands as a whole; it picks the colour of the bar and the closing line. */
export enum PluginProcessingPhase {
  /** A step still runs: the accent. */
  Running = 'running',
  /** Every step that was to run has finished: green. */
  Done = 'done',
  /** A step failed: red, with the reason. */
  Failed = 'failed',
}

/** Closed set of the stages the server streams for a running change; the strings are the API's enum names. */
export enum PluginChangeStage {
  /** The package is being downloaded from the registry. */
  Download = 'Download',
  /** The package is being checked. */
  Verify = 'Verify',
  /** The package is being put in place, or a removed plugin's files deleted. */
  Stage = 'Stage',
  /** The change is being applied in the running server. */
  Apply = 'Apply',
  /** The server has started its restart to apply the change. */
  Restart = 'Restart',
}

/** Closed set of the event names a streamed plugin change sends. */
export enum PluginChangeEvent {
  /** A step moved on: the data is a {@link PluginChangeProgressDto}. */
  Progress = 'progress',
  /** The change ended well: the data is the answer the JSON call carries. */
  Done = 'done',
  /** The change was refused: the data is the standard error body. */
  Failed = 'failed',
}

/** The data of one `progress` event of a streamed plugin change. */
export interface PluginChangeProgressDto {
  /** The stage the change is in. */
  stage: PluginChangeStage
  /** Bytes of the package downloaded so far; zero outside the download. */
  bytesDone: number
  /** Size of the package the registry declared, null when it declared none or outside the download. */
  bytesTotal: number | null
}

/** Told each step of a streamed plugin change as it arrives. */
export type PluginChangeListener = (progress: PluginChangeProgressDto) => void

/** Closed set of the stages of a server restart the panel waits through; the strings are the parts of the locale keys. */
export enum PluginRestartState {
  /** No restart is under way. */
  Idle = 'idle',
  /** The restart was asked for and the panel waits for the server to come back. */
  Restarting = 'restarting',
  /** The server answered again as a new process and the plugin list is read. */
  Running = 'running',
  /** The server did not come back within the allowed time. */
  TimedOut = 'timedOut',
}
