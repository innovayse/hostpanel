/**
 * Backend route roots used by more than one request. A request builds its URL from one of these
 * plus the member id or action, so a route is written once and renamed in one place.
 */

/** Root of each backend route family; the value is the path under `/api`. */
export enum ApiPath {
  /** `/admin/cancellation-requests` collection and its members. */
  AdminCancellationRequests = '/admin/cancellation-requests',
  /** `/admin/client-groups` collection and its members. */
  AdminClientGroups = '/admin/client-groups',
  /** `/admin/currencies` collection and its members. */
  AdminCurrencies = '/admin/currencies',
  /** `/admin/service-change-requests` collection and its members. */
  AdminServiceChangeRequests = '/admin/service-change-requests',
  /** `/admin/dashboard` collection and its members. */
  AdminDashboard = '/admin/dashboard',
  /** `/admin/email-campaigns` collection and its members. */
  AdminEmailCampaigns = '/admin/email-campaigns',
  /** `/admin/email-logs` collection and its members. */
  AdminEmailLogs = '/admin/email-logs',
  /** `/admin/email-templates` collection and its members. */
  AdminEmailTemplates = '/admin/email-templates',
  /** `/admin/faqs` collection and its members. */
  AdminFaqs = '/admin/faqs',
  /** `/admin/fraud/blocklist` collection and its members. */
  AdminFraudBlockList = '/admin/fraud/blocklist',
  /** `/admin/fraud/log` collection. */
  AdminFraudLog = '/admin/fraud/log',
  /** `/admin/fraud/settings` document. */
  AdminFraudSettings = '/admin/fraud/settings',
  /** `/admin/integrations` collection and its members. */
  AdminIntegrations = '/admin/integrations',
  /** `/admin/knowledgebase` collection and its members. */
  AdminKnowledgebase = '/admin/knowledgebase',
  /** `/admin/knowledgebase/categories` collection and its members. */
  AdminKnowledgebaseCategories = '/admin/knowledgebase/categories',
  /** `/admin/locations` collection and its members. */
  AdminLocations = '/admin/locations',
  /** `/admin/migrations` collection and its members. */
  AdminMigrations = '/admin/migrations',
  /** `/admin/notification-channels` collection and its members. */
  AdminNotificationChannels = '/admin/notification-channels',
  /** `/admin/partners` collection and its members. */
  AdminPartners = '/admin/partners',
  /** `/admin/plugins` collection and its members. */
  AdminPlugins = '/admin/plugins',
  /** `/admin/plugins/slots` collection and its members. */
  AdminPluginSlots = '/admin/plugins/slots',
  /** `/admin/plugins/ui` index of the plugin pages and menu items, and each page by its path. */
  AdminPluginUi = '/admin/plugins/ui',
  /** `/admin/products` the paged staff product list. */
  AdminProducts = '/admin/products',
  /** `/admin/projects` collection and its members. */
  AdminProjects = '/admin/projects',
  /** `/admin/server-groups` collection and its members. */
  AdminServerGroups = '/admin/server-groups',
  /** `/admin/servers` collection and its members. */
  AdminServers = '/admin/servers',
  /** `/admin/services` the staff routes of one service that the plain `/services` collection does not hold. */
  AdminServices = '/admin/services',
  /** `/admin/servers/options` the unpaged lean server lookup the pickers and the dashboard read. */
  AdminServerOptions = '/admin/servers/options',
  /** `/admin/servers/modules`: the control panel modules a server can use, the host's own and the ones installed plugins declare. */
  AdminServerModules = '/admin/servers/modules',
  /** `/admin/servers/plugin-settings`: the per-server fields a module's plugin declares, with what a server has saved for them. */
  AdminServerPluginSettings = '/admin/servers/plugin-settings',
  /** `/admin/release-status`: installed version and latest GitHub release. */
  AdminReleaseStatus = '/admin/release-status',
  /** `/admin/version`: installed version, readable by every staff role. */
  AdminVersion = '/admin/version',
  /** `/admin/settings` collection and its members. */
  AdminSettings = '/admin/settings',
  /** `/admin/slides` collection and its members. */
  AdminSlides = '/admin/slides',
  /** `/admin/tax-rules` collection and its members. */
  AdminTaxRules = '/admin/tax-rules',
  /** `/admin/testimonials` collection and its members. */
  AdminTestimonials = '/admin/testimonials',
  /** `/admin/tld-configs` collection and its members. */
  AdminTldConfigs = '/admin/tld-configs',
  /** `/admin/users` collection and its members. */
  AdminUsers = '/admin/users',
  /** `/admin/vat-rates` collection and its members. */
  AdminVatRates = '/admin/vat-rates',
  /** `/announcements` collection and its members. */
  Announcements = '/announcements',
  /** `/auth` collection and its members. */
  Auth = '/auth',
  /** `/auth/logout` collection and its members. */
  AuthLogout = '/auth/logout',
  /** `/billing` collection and its members. */
  Billing = '/billing',
  /** `/billing/accounting-events` the failed accounting deliveries and their retry. */
  BillingAccountingEvents = '/billing/accounting-events',
  /** `/billing/billable-items` collection and its members. */
  BillingBillableItems = '/billing/billable-items',
  /** `/billing/quotes` collection and its members. */
  BillingQuotes = '/billing/quotes',
  /** `/clients` collection and its members. */
  Clients = '/clients',
  /** `/domains` collection and its members. */
  Domains = '/domains',
  /** `/downloads` collection and its members. */
  Downloads = '/downloads',
  /** `/downloads/categories` collection and its members. */
  DownloadsCategories = '/downloads/categories',
  /** `/network-issues` collection and its members. */
  NetworkIssues = '/network-issues',
  /** `/orders` collection and its members. */
  Orders = '/orders',
  /** `/payment-method-names` readable names of the stored gateway ids. */
  PaymentMethodNames = '/payment-method-names',
  /** `/payment-methods` list of the methods a checkout can offer. */
  PaymentMethods = '/payment-methods',
  /** `/predefined-replies` collection and its members. */
  PredefinedReplies = '/predefined-replies',
  /** `/predefined-replies/categories` collection and its members. */
  PredefinedRepliesCategories = '/predefined-replies/categories',
  /** `/products/bundles` collection and its members. */
  ProductBundles = '/products/bundles',
  /** `/product-features` collection and its members. */
  ProductFeatures = '/product-features',
  /** `/products` collection and its members. */
  Products = '/products',
  /** `/provisioning` collection and its members. */
  Provisioning = '/provisioning',
  /** `/quotes` collection and its members. */
  Quotes = '/quotes',
  /** `/reports` collection and its members. */
  Reports = '/reports',
  /** `/services` collection and its members. */
  Services = '/services',
  /** `/tickets` collection and its members. */
  Tickets = '/tickets',
  /** `/tickets/client` collection and its members. */
  TicketsClient = '/tickets/client',
  /** `/tickets/departments` collection and its members. */
  TicketsDepartments = '/tickets/departments',
  /** `/transactions` collection and its members. */
  Transactions = '/transactions',
}

/** Prefix the same-origin proxy mounts the backend under; every request URL starts with it. */
export const API_BASE = '/api'

/**
 * Builds the endpoint path of one report under `/api/reports`. This is an API path, not a router
 * page: use `reportPagePath` for navigation.
 *
 * @param slug - Report slug, e.g. `invoices`.
 * @param suffix - Optional member under the report, e.g. `export`.
 * @returns `/reports/<slug>` or `/reports/<slug>/<suffix>`.
 */
export const reportApiPath = (slug: string, suffix?: string): string =>
  suffix ? `${ApiPath.Reports}/${slug}/${suffix}` : `${ApiPath.Reports}/${slug}`

/**
 * Builds the address of the icon an installed plugin ships, for an `<img>`: the same-origin staff route the plugin list's
 * `iconUrl` points at, with the plugin's version as the address's query (the same `v` the list's `iconUrl` carries), so an
 * updated plugin is a new address and its new icon shows at once instead of when the cached one expires.
 *
 * @param pluginId - Plugin id as its manifest declares it.
 * @param version - The plugin's version, as the API reports it next to the plugin.
 * @returns `/api/admin/plugins/<id>/icon?v=<version>`.
 */
export const pluginIconPath = (pluginId: string, version: string): string =>
  `${API_BASE}${ApiPath.AdminPlugins}/${encodeURIComponent(pluginId)}/icon?v=${encodeURIComponent(version)}`

/** Address of the liveness probe. The API serves it at the root, outside {@link API_BASE}. */
export const HEALTH_PATH = '/health'
