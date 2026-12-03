/**
 * The admin's main navigation: the one place that decides which entries the sidebar shows, in
 * which order and under which section label. The desktop sidebar and the phone menu drawer both
 * draw this list, so their order cannot drift apart. The Add-ons section is built from the menu
 * items plugins declare ({@link withAddons}) and is left out while no plugin declares one.
 */
import { Icon, pluginIcon } from '@/lib/icons'
import { AppRoute } from '@/lib/routes'
import type { PluginMenuLink } from '@/types/pluginui'

/** Closed set of sidebar sections, by daily frequency and workflow: home, sales, support, catalog, infrastructure, insights, add-ons, system. */
export enum NavSectionId {
  /** The dashboard, alone and without a heading. */
  Home = 'home',
  /** Clients, orders, billing and domains. */
  Sales = 'sales',
  /** Support tickets and the help content. */
  Support = 'support',
  /** What the storefront shows: its content pages. */
  Catalog = 'catalog',
  /** Servers, integrations and plugins. */
  Infrastructure = 'infrastructure',
  /** Reports. */
  Insights = 'insights',
  /** The pages plugins add, one entry per menu item a plugin declares. */
  Addons = 'addons',
  /** Rarely used tools: settings, fraud and migration. */
  System = 'system',
}

/** What a sub-menu link can flag as waiting for the operator, each kind counted by the dashboard statistics. */
export enum NavAttention {
  /** Tickets awaiting a reply. */
  OpenTickets = 'openTickets',
}

/** A sub-menu child item. */
export interface NavChild {
  /** Route path. */
  to: string
  /** i18n key for the short menu label. */
  labelKey: string
  /** i18n key for the full title of the page, when it is longer than the menu label; the page is titled by `labelKey` when absent. */
  titleKey?: string
  /** What the link counts as waiting for the operator; a count badge is drawn on it only while that count is above zero. */
  attention?: NavAttention
}

/** What every top-level item carries besides its label. */
interface NavItemBase {
  /** Route path (used when no children). */
  to: string
  /** Inner SVG markup of the icon, drawn by `UiIcon` in the sidebar, the rail and the command palette. */
  icon: string
  /** Optional sub-menu items. */
  children?: NavChild[]
  /** i18n key for the full title of the page, when it is longer than the menu label; the page is titled by `labelKey` when absent. */
  titleKey?: string
}

/**
 * A top-level navigation item, optionally with children. Its label is an i18n key for the panel's own
 * entries, or the text the API already put in the operator's language for a plugin's entry.
 */
export type NavItem = NavItemBase & (
  | {
    /** i18n key for the display label. */
    labelKey: string
    /** Not set on an entry of the panel's own. */
    label?: never
  }
  | {
    /** Not set on a plugin's entry. */
    labelKey?: never
    /** The display label, already translated by the API. */
    label: string
  })

/** A labelled group of top-level items. */
export interface NavSection {
  /** Stable id of the section, also used for its test id. */
  id: NavSectionId
  /** i18n key for the section label; a section without one is drawn without a heading. */
  labelKey?: string
  /** The section's items, in display order. */
  items: NavItem[]
}

/** The sidebar sections and their items, in display order. */
export const NAV_SECTIONS: readonly NavSection[] = [
  {
    /** The landing page, under no heading. */
    id: NavSectionId.Home,
    items: [
      {
        to: AppRoute.Dashboard, labelKey: 'nav.dashboard',
        icon: Icon.Dashboard,
      },
    ],
  },
  {
    /** Sales. */
    id: NavSectionId.Sales, labelKey: 'nav.sections.sales',
    items: [
      {
        to: AppRoute.Clients, labelKey: 'nav.clients',
        icon: Icon.Users,
        children: [
          { to: AppRoute.Clients, labelKey: 'nav.clientsChildren.view' },
          { to: AppRoute.ClientsUsers, labelKey: 'nav.clientsChildren.users', titleKey: 'clients.manageUsers.manageUsers' },
          { to: AppRoute.ClientsGroups, labelKey: 'nav.clientsChildren.groups', titleKey: 'clients.clientGroups.title' },
          { to: AppRoute.ClientsSharedHostings, labelKey: 'nav.clientsChildren.sharedHostings', titleKey: 'services.servicesList.services' },
          { to: AppRoute.ClientsAddons, labelKey: 'nav.clientsChildren.addons', titleKey: 'clients.serviceAddons.serviceAddons' },
          { to: AppRoute.ClientsCancellations, labelKey: 'nav.clientsChildren.cancellations', titleKey: 'clients.cancellationRequests.cancellationRequests' },
          { to: AppRoute.ClientsPlanChanges, labelKey: 'nav.clientsChildren.planChanges' },
          { to: AppRoute.ClientsAffiliates, labelKey: 'nav.clientsChildren.affiliates', titleKey: 'clients.manageAffiliates.manageAffiliates' },
        ],
      },
      {
        to: AppRoute.Orders, labelKey: 'nav.orders',
        icon: Icon.Cart,
      },
      {
        to: AppRoute.Billing, labelKey: 'nav.billing',
        icon: Icon.CreditCard,
        children: [
          { to: AppRoute.BillingTransactions, labelKey: 'nav.billingChildren.transactions' },
          { to: AppRoute.BillingInvoices, labelKey: 'nav.billingChildren.invoices', titleKey: 'shared.invoices' },
          { to: AppRoute.BillingBillableItems, labelKey: 'nav.billingChildren.billableItems', titleKey: 'billing.billableItems.billableItems' },
          { to: AppRoute.BillingQuotes, labelKey: 'nav.billingChildren.quotes', titleKey: 'shared.quotes' },
          { to: AppRoute.BillingOfflineCc, labelKey: 'nav.billingChildren.offlineCc', titleKey: 'billing.offlineCC.offlineCreditCardProcessing' },
          { to: AppRoute.BillingDisputes, labelKey: 'nav.billingChildren.disputes', titleKey: 'billing.disputes.listDisputes' },
          { to: AppRoute.BillingGatewayLog, labelKey: 'nav.billingChildren.gatewayLog', titleKey: 'billing.gatewayLog.gatewayTransactionLog' },
          { to: AppRoute.BillingPaymentClaims, labelKey: 'nav.billingChildren.paymentClaims', titleKey: 'billing.paymentClaims.heading' },
          { to: AppRoute.BillingBankTransfers, labelKey: 'nav.billingChildren.bankTransfers', titleKey: 'billing.bankTransfers.heading' },
          { to: AppRoute.BillingCreditNotes, labelKey: 'nav.billingChildren.creditNotes', titleKey: 'billing.creditNotes.heading' },
          { to: AppRoute.BillingRenewals, labelKey: 'nav.billingChildren.renewals', titleKey: 'billing.renewals.heading' },
          { to: AppRoute.BillingAccountingFailures, labelKey: 'nav.billingChildren.accountingFailures', titleKey: 'billing.accountingFailures.heading' },
        ],
      },
      {
        to: AppRoute.Domains, labelKey: 'nav.domains',
        icon: Icon.Globe,
      },
    ],
  },
  {
    /** Support. */
    id: NavSectionId.Support, labelKey: 'nav.sections.support',
    items: [
      {
        to: AppRoute.Support, labelKey: 'nav.support',
        icon: Icon.LifeBuoy,
        children: [
          { to: AppRoute.SupportOverview, labelKey: 'nav.supportChildren.overview', titleKey: 'support.supportOverview.supportOverview' },
          { to: AppRoute.SupportTickets, labelKey: 'nav.supportChildren.tickets', titleKey: 'support.supportTickets.supportTickets', attention: NavAttention.OpenTickets },
          { to: AppRoute.SupportTicketsNew, labelKey: 'nav.supportChildren.newTicket', titleKey: 'shared.openNewTicket' },
          { to: AppRoute.SupportPredefinedReplies, labelKey: 'nav.supportChildren.predefinedReplies', titleKey: 'support.predefinedReplies.predefinedReplies' },
          { to: AppRoute.SupportAnnouncements, labelKey: 'nav.supportChildren.announcements' },
          { to: AppRoute.SupportEmailCampaigns, labelKey: 'nav.supportChildren.emailCampaigns' },
          { to: AppRoute.SupportDownloads, labelKey: 'nav.supportChildren.downloads' },
          { to: AppRoute.SupportKnowledgebase, labelKey: 'nav.supportChildren.knowledgebase' },
          { to: AppRoute.SupportNetworkIssues, labelKey: 'nav.supportChildren.networkIssues', titleKey: 'shared.networkIssues' },
        ],
      },
    ],
  },
  {
    /** Catalog. */
    id: NavSectionId.Catalog, labelKey: 'nav.sections.catalog',
    items: [
      {
        to: AppRoute.Storefront, labelKey: 'nav.storefront',
        icon: Icon.Storefront,
        children: [
          { to: AppRoute.StorefrontTestimonials, labelKey: 'nav.storefrontChildren.testimonials' },
          { to: AppRoute.StorefrontPartners, labelKey: 'nav.storefrontChildren.partners' },
          { to: AppRoute.StorefrontProjects, labelKey: 'nav.storefrontChildren.projects' },
          { to: AppRoute.StorefrontFaqs, labelKey: 'nav.storefrontChildren.faqs', titleKey: 'nav.storefrontTitles.faqs' },
          { to: AppRoute.StorefrontLocations, labelKey: 'nav.storefrontChildren.locations', titleKey: 'nav.storefrontTitles.locations' },
        ],
      },
    ],
  },
  {
    /** Infrastructure. */
    id: NavSectionId.Infrastructure, labelKey: 'nav.sections.infrastructure',
    items: [
      {
        to: AppRoute.Servers, labelKey: 'nav.servers',
        icon: Icon.Rack,
      },
      {
        to: AppRoute.Integrations, labelKey: 'nav.integrations',
        icon: Icon.Zap,
      },
      {
        to: AppRoute.Plugins, labelKey: 'nav.plugins', titleKey: 'plugins.plugins.pluginManager',
        icon: Icon.Puzzle,
      },
    ],
  },
  {
    /** Insights. */
    id: NavSectionId.Insights, labelKey: 'nav.sections.insights',
    items: [
      {
        to: AppRoute.Reports, labelKey: 'nav.reports',
        icon: Icon.BarChart,
      },
    ],
  },
  {
    /** System. */
    id: NavSectionId.System, labelKey: 'nav.sections.system',
    items: [
      {
        to: AppRoute.Settings, labelKey: 'nav.settings',
        icon: Icon.Settings,
        children: [
          { to: AppRoute.SettingsGeneral, labelKey: 'nav.settingsChildren.general', titleKey: 'settings.systemSettings' },
          { to: AppRoute.SettingsProducts, labelKey: 'nav.settingsChildren.products' },
          { to: AppRoute.SettingsProductBundles, labelKey: 'nav.settingsChildren.productBundles' },
          { to: AppRoute.SettingsTldPricing, labelKey: 'nav.settingsChildren.tldPricing', titleKey: 'settings.tldConfigs.tldPricing' },
          { to: AppRoute.SettingsSlides, labelKey: 'nav.settingsChildren.slides' },
          { to: AppRoute.SettingsEmailTemplates, labelKey: 'nav.settingsChildren.emailTemplates', titleKey: 'settings.emailTemplates.emailTemplates' },
          { to: AppRoute.SettingsNotificationChannels, labelKey: 'nav.settingsChildren.notificationChannels', titleKey: 'notificationChannels.title' },
          { to: AppRoute.IntegrationsPayments, labelKey: 'nav.settingsChildren.gateways' },
          { to: AppRoute.SettingsCurrencies, labelKey: 'nav.settingsChildren.currencies' },
          { to: AppRoute.SettingsTaxRules, labelKey: 'nav.settingsChildren.taxRules', titleKey: 'taxRules.title' },
          { to: AppRoute.SettingsVatRates, labelKey: 'nav.settingsChildren.vatRates', titleKey: 'vatRates.title' },
        ],
      },
      {
        to: AppRoute.Fraud, labelKey: 'nav.fraud',
        icon: Icon.Shield,
        children: [
          { to: AppRoute.FraudSettings, labelKey: 'nav.fraudChildren.settings', titleKey: 'fraud.settings.title' },
          { to: AppRoute.FraudBlockLists, labelKey: 'nav.fraudChildren.blockLists' },
          { to: AppRoute.FraudLog, labelKey: 'nav.fraudChildren.log' },
        ],
      },
      {
        to: AppRoute.Migration, labelKey: 'nav.migration', titleKey: 'migration.migration.migrationTools',
        icon: Icon.Upload,
      },
    ],
  },
]

/**
 * The sidebar sections with the Add-ons section of the plugins' menu items, placed before System. The
 * section is left out while no plugin declares an item, so a panel without plugins shows only its own.
 *
 * @param sections - The panel's own sections, in display order.
 * @param links - The plugins' menu entries, already in display order.
 * @returns The sections to draw.
 */
export const withAddons = (sections: readonly NavSection[], links: readonly PluginMenuLink[]): NavSection[] => {
  if (links.length === 0) {
    return [...sections]
  }
  const addons: NavSection = {
    id: NavSectionId.Addons,
    labelKey: 'nav.sections.addons',
    items: links.map((link) => ({ to: link.to, label: link.label, icon: pluginIcon(link.icon) })),
  }
  const system = sections.findIndex((section) => section.id === NavSectionId.System)
  const at = system === -1 ? sections.length : system
  return [...sections.slice(0, at), addons, ...sections.slice(at)]
}

/**
 * The i18n key of the title a navigation entry's page shows in its header: the entry's full `titleKey`, or its
 * menu `labelKey` when the page is titled as the menu says. The sidebar, the breadcrumb and the page header all
 * read the names from the same entry, so the menu and the page cannot drift apart.
 *
 * @param to - Route path of the entry (an `AppRoute` value).
 * @returns The locale key of the page title.
 * @throws Error when no entry of the panel's own navigation has that path.
 */
export const navTitleKey = (to: string): string => {
  for (const section of NAV_SECTIONS) {
    for (const item of section.items) {
      const entry = item.to === to ? item : item.children?.find((child) => child.to === to)
      if (entry) {
        const key = entry.titleKey ?? entry.labelKey
        if (key) {
          return key
        }
      }
    }
  }
  throw new Error(`No navigation entry for ${to}`)
}

/**
 * The route path of the one navigation entry the address belongs to: the entry or sub-menu page with the longest
 * path the address lies under, on a segment boundary (`/support/tickets/new` is its own page and not Tickets, `/support/tickets/7`
 * is Tickets, `/support/tickets-archive` is no page of Tickets). A query string or hash is ignored. The sidebar marks
 * exactly this entry, so a parent never lights up beside the page below it.
 *
 * @param sections - The navigation sections to search, plugin entries included.
 * @param address - The path being shown, with or without a query string or hash.
 * @returns The path of the most specific entry, or null when the address lies under none.
 */
export const activeNavPath = (sections: readonly NavSection[], address: string): string | null => {
  const path = address.split(/[?#]/)[0] ?? address
  let best: string | null = null
  for (const section of sections) {
    for (const item of section.items) {
      for (const to of [item.to, ...(item.children ?? []).map((child) => child.to)]) {
        const lies = path === to || path.startsWith(`${to}/`)
        if (lies && (best === null || to.length > best.length)) {
          best = to
        }
      }
    }
  }
  return best
}

/**
 * Whether a top-level entry holds the active page: it is the active entry itself or the active page is one of its sub-menu links.
 *
 * @param item - The top-level entry.
 * @param active - The path from {@link activeNavPath}.
 * @returns True when the entry should be marked.
 */
export const isNavItemActive = (item: NavItem, active: string | null): boolean =>
  active !== null && (item.to === active || (item.children ?? []).some((child) => child.to === active))
