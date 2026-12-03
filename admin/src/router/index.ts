/** Route table and navigation guard of the admin SPA. */
import type { Component } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'
import { authMiddleware } from '@/middleware/auth'
import MainLayout from '@/layouts/MainLayout.vue'
import { REPORTS } from '@/lib/reports'
import { AppRoute } from '@/lib/routes'
import { withRetry, withViewFile } from '@/lib/lazyRoute'
import { withSkeletons } from '@/lib/skeletonRegistry'
import { prefetchRoute } from '@/lib/prefetchRoute'
import { navigationAdmitted, navigationFailed, navigationSettled } from '@/middleware/navigation'

/** Every view and layout but the shell layout as a lazy loader, keyed by its path relative to this file; Vite splits each into its own chunk. */
const loaders = import.meta.glob<{ default: Component }>(['../views/*.vue', '../layouts/*.vue', '!../layouts/MainLayout.vue'])

/**
 * Looks up one routed file and makes it a lazy route component.
 *
 * Views and layouts alike are plain `() => import()` loaders, the lazy form vue-router supports; the
 * router awaits them before it switches screens, and the navigation store tells the shell about that
 * wait (see `middleware/navigation.ts`). Each loader retries a failed download, so one dropped request
 * does not leave the click with no effect. The loader is tagged with its file, which is how `withSkeletons` finds the
 * skeleton schema of the screen it loads.
 *
 * @param file - Path under `src/`, such as `views/LoginView.vue` or `layouts/ClientLayout.vue`.
 * @returns The loader to put in a route record.
 * @throws When no such file exists, so a typo fails when the table is built rather than on navigation.
 */
const lazy = (file: string): (() => Promise<{ default: Component }>) => {
  const loader = loaders[`../${file}`]
  if (!loader) {
    throw new Error(`Unknown routed file: ${file}`)
  }
  return withViewFile(withRetry(loader), file)
}

/**
 * Sends a bare client URL to its summary tab.
 *
 * @param to - The requested location.
 * @param to.path - Its path.
 * @returns The same path with `/summary` appended.
 */
const clientSummaryRedirect = (to: { path: string }): { path: string } => ({ path: `${to.path.replace(/\/$/, '')}/summary` })

/**
 * Every navigation starts at the top of the page.
 *
 * @returns The scroll position to restore.
 */
const scrollToTop = (): { top: number } => ({ top: 0 })

/** The application router; every screen is a lazily loaded view under the authenticated layout. */
const router = createRouter({
  history: createWebHistory(),
  scrollBehavior: scrollToTop,
  routes: withSkeletons([
    {
      // Not `public: true`. The guard judges this route on its own terms (setup still
      // outstanding, and a deployment that owns its own accounts) and the public rule
      // would bounce the operator to /dashboard the moment registration signed them in,
      // before they had claimed the Admin role.
      path: AppRoute.Setup,
      component: lazy('views/SetupView.vue'),
      meta: { setup: true },
    },
    {
      // No meta: any visitor may see it, and it must not bounce a signed-in non-admin back to the
      // panel, which would send them straight here again.
      path: AppRoute.Forbidden,
      component: lazy('views/ForbiddenView.vue'),
    },
    {
      path: '/verify-email',
      component: lazy('views/VerifyEmailView.vue'),
      meta: { public: true },
    },
    {
      path: AppRoute.Login,
      component: lazy('views/LoginView.vue'),
      meta: { public: true },
    },
    // /auth/callback is gone with the browser-side code exchange: the SSO returns to
    // /api/auth/callback, which the API answers using the client secret.
    {
      path: '/',
      // The one eager layout: it holds the sidebar and the topbar, so a hard load draws them at once and only the screen
      // inside waits for its chunk (see RoutedView, which draws this record itself while the screen below it loads).
      component: MainLayout,
      meta: { requiresAuth: true, shell: true },
      children: [
        { path: '', redirect: AppRoute.Dashboard },
        { path: 'dashboard', component: lazy('views/DashboardView.vue') },
        { path: 'notifications', component: lazy('views/NotificationsView.vue'), meta: { crumb: 'common.notifications' } },
        { path: 'clients', component: lazy('views/ClientsListView.vue') },
        { path: 'clients/add', component: lazy('views/AddClientView.vue') },
        { path: 'clients/users', component: lazy('views/ManageUsersView.vue') },
        { path: 'clients/groups', component: lazy('views/ClientGroupsView.vue') },
        { path: 'clients/shared-hostings', component: lazy('views/ServicesListView.vue') },
        { path: 'clients/addons', component: lazy('views/ServiceAddonsView.vue') },
        // The registrations table was the domain list under another address; a bookmark to it opens the domain list.
        { path: 'clients/domain-registrations', redirect: AppRoute.Domains },
        { path: 'clients/cancellations', component: lazy('views/CancellationRequestsView.vue') },
        { path: 'clients/plan-changes', component: lazy('views/ServiceChangeRequestsView.vue') },
        { path: 'clients/affiliates', component: lazy('views/ManageAffiliatesView.vue') },
        {
          path: 'clients/:id',
          component: lazy('layouts/ClientLayout.vue'),
          children: [
            { path: '', redirect: clientSummaryRedirect },
            { path: 'summary', component: lazy('views/ClientSummaryView.vue') },
            { path: 'profile', component: lazy('views/ClientProfileView.vue') },
            { path: 'services', component: lazy('views/ClientServicesListView.vue') },
            { path: 'services/:serviceId', component: lazy('views/ClientServiceDetailView.vue') },
            { path: 'users', component: lazy('views/ClientUsersView.vue') },
            { path: 'contacts', component: lazy('views/ClientContactsView.vue') },
            { path: 'billable-items', component: lazy('views/ClientBillableItemsView.vue') },
            { path: 'invoices', component: lazy('views/ClientInvoicesView.vue') },
            { path: 'quotes', component: lazy('views/ClientQuotesView.vue') },
            { path: 'transactions', component: lazy('views/ClientTransactionsView.vue') },
            { path: 'credit', component: lazy('views/ClientCreditView.vue') },
            { path: 'tickets', component: lazy('views/ClientTicketsView.vue') },
            { path: 'tickets/new', component: lazy('views/ClientOpenTicketView.vue') },
            { path: 'tickets/:ticketId', component: lazy('views/ClientTicketDetailView.vue') },
            { path: 'emails', component: lazy('views/ClientEmailsView.vue') },
            { path: 'log', component: lazy('views/ClientLogView.vue') },
            { path: 'domains', component: lazy('views/ClientDomainsListView.vue') },
            { path: 'domains/:domainId', component: lazy('views/ClientDomainDetailView.vue') },
          ],
        },
        {
          path: 'billing',
          children: [
            { path: '', redirect: 'invoices' },
            { path: 'invoices', component: lazy('views/InvoicesListView.vue') },
            { path: 'invoices/:id/:action', component: lazy('views/InvoiceDetailView.vue') },
            { path: 'renewals', component: lazy('views/UpcomingRenewalsView.vue') },
            { path: 'credit-notes', component: lazy('views/CreditNotesListView.vue') },
            { path: 'credit-notes/:id', component: lazy('views/CreditNoteDetailView.vue') },
            { path: ':id', component: lazy('views/InvoiceDetailView.vue') },
            { path: 'billable-items', component: lazy('views/BillableItemsView.vue') },
            { path: 'billable-items/add', component: lazy('views/AddBillableItemView.vue') },
            { path: 'quotes', component: lazy('views/QuotesListView.vue') },
            { path: 'quotes/add', component: lazy('views/AddQuoteView.vue') },
            { path: 'quotes/new', component: lazy('views/QuoteDetailView.vue') },
            { path: 'quotes/:id', component: lazy('views/QuoteDetailView.vue') },
            { path: 'offline-cc', component: lazy('views/OfflineCCView.vue') },
            { path: 'disputes', component: lazy('views/DisputesView.vue') },
            { path: 'gateway-log', component: lazy('views/GatewayLogView.vue') },
            { path: 'accounting-failures', component: lazy('views/AccountingFailuresView.vue') },
            { path: 'payment-claims', component: lazy('views/PaymentClaimsView.vue') },
            { path: 'bank-transfers', component: lazy('views/PendingBankTransfersView.vue') },
            { path: 'transactions', component: lazy('views/TransactionsListView.vue') },
            { path: 'add-transaction', component: lazy('views/AddTransactionView.vue') },
            { path: 'transactions/:id/edit', component: lazy('views/EditTransactionView.vue') },
          ],
        },
        {
          path: 'reports',
          component: lazy('layouts/ReportsLayout.vue'),
          children: [
            { path: '', redirect: AppRoute.ReportsDailyPerformance },
            // The report was named after the scheme it replaced; a saved link or bookmark to the old address lands on it.
            { path: 'vat-moss', redirect: AppRoute.ReportsOss },
            /** One route per catalogued report. */
            ...REPORTS.map(r => ({ path: r.slug, component: lazy(r.file) })),
          ],
        },
        { path: 'orders', component: lazy('views/OrdersListView.vue') },
        { path: 'orders/:id', component: lazy('views/OrderDetailView.vue') },
        { path: 'services', component: lazy('views/ServicesListView.vue') },
        { path: 'domains', component: lazy('views/DomainsListView.vue') },
        { path: 'support', redirect: AppRoute.SupportOverview },
        { path: 'support/overview', component: lazy('views/SupportOverviewView.vue') },
        { path: 'support/tickets', component: lazy('views/SupportTicketsView.vue') },
        { path: 'support/tickets/new', component: lazy('views/SupportOpenTicketView.vue') },
        { path: 'support/tickets/:id', component: lazy('views/SupportTicketDetailView.vue') },
        { path: 'support/predefined-replies', component: lazy('views/PredefinedRepliesView.vue') },
        { path: 'support/announcements', component: lazy('views/AnnouncementsListView.vue') },
        { path: 'support/announcements/new', component: lazy('views/AnnouncementFormView.vue') },
        { path: 'support/announcements/:id/edit', component: lazy('views/AnnouncementFormView.vue') },
        { path: 'support/email-campaigns', component: lazy('views/EmailCampaignsListView.vue') },
        { path: 'support/email-campaigns/new', component: lazy('views/EmailCampaignFormView.vue') },
        { path: 'support/email-campaigns/:id', component: lazy('views/EmailCampaignFormView.vue') },
        { path: 'support/downloads', component: lazy('views/DownloadsView.vue') },
        { path: 'support/knowledgebase', component: lazy('views/KnowledgebaseView.vue') },
        { path: 'support/network-issues', component: lazy('views/NetworkIssuesView.vue') },
        { path: 'support/network-issues/new', component: lazy('views/NetworkIssueFormView.vue') },
        { path: 'support/network-issues/:id/edit', component: lazy('views/NetworkIssueFormView.vue') },
        { path: 'plugins', component: lazy('views/PluginsView.vue') },
        { path: 'plugins/:id', component: lazy('views/PluginDetailsView.vue') },
        // A page a plugin adds: the API matches the segments below the plugin id against its page templates.
        { path: 'apps/:plugin/:page*', component: lazy('views/PluginPageView.vue') },
        { path: 'servers', component: lazy('views/ServersView.vue') },
        { path: 'integrations/:slug/configure', component: lazy('views/IntegrationDetailView.vue') },
        { path: 'fraud', redirect: AppRoute.FraudSettings },
        { path: 'fraud/settings', component: lazy('views/FraudSettingsView.vue') },
        { path: 'fraud/block-lists', component: lazy('views/FraudBlockListsView.vue') },
        { path: 'fraud/log', component: lazy('views/FraudLogView.vue') },
        { path: 'migration', component: lazy('views/MigrationView.vue') },
        {
          path: 'integrations',
          component: lazy('layouts/IntegrationsLayout.vue'),
          children: [
            { path: '', redirect: AppRoute.IntegrationsPayments },
            { path: ':category', component: lazy('views/IntegrationsView.vue') },
          ],
        },
        { path: 'settings', component: lazy('views/SettingsIndexView.vue') },
        { path: 'settings/general', component: lazy('views/SystemSettingsView.vue') },
        { path: 'settings/email-templates', component: lazy('views/EmailTemplatesView.vue') },
        { path: 'settings/notification-channels', component: lazy('views/NotificationChannelsView.vue') },
        { path: 'settings/products', component: lazy('views/ProductsView.vue') },
        { path: 'settings/product-bundles', component: lazy('views/ProductBundlesView.vue') },
        { path: 'settings/slides', component: lazy('views/SlidesView.vue') },
        { path: 'settings/slides/create', component: lazy('views/SlideFormView.vue') },
        { path: 'settings/slides/:id/edit', component: lazy('views/SlideFormView.vue') },
        { path: 'settings/tld-pricing', component: lazy('views/TldConfigsView.vue') },
        { path: 'settings/tld-pricing/create', component: lazy('views/TldConfigFormView.vue') },
        { path: 'settings/tld-pricing/:id/edit', component: lazy('views/TldConfigFormView.vue') },
        // The old gateways table read an endpoint that never existed; payment gateways are configured
        // under Integrations, so a bookmark to the old address goes there.
        { path: 'settings/gateways', redirect: AppRoute.IntegrationsPayments },
        { path: 'settings/currencies', component: lazy('views/CurrenciesView.vue') },
        { path: 'settings/currencies/create', component: lazy('views/CurrencyFormView.vue') },
        { path: 'settings/currencies/:code/edit', component: lazy('views/CurrencyFormView.vue') },
        { path: 'settings/tax-rules', component: lazy('views/TaxRulesView.vue') },
        { path: 'settings/tax-rules/create', component: lazy('views/TaxRuleFormView.vue') },
        { path: 'settings/tax-rules/:id/edit', component: lazy('views/TaxRuleFormView.vue') },
        { path: 'settings/vat-rates', component: lazy('views/VatRatesView.vue') },
        { path: 'storefront/testimonials', component: lazy('views/TestimonialsView.vue') },
        { path: 'storefront/testimonials/create', component: lazy('views/TestimonialFormView.vue') },
        { path: 'storefront/testimonials/:id/edit', component: lazy('views/TestimonialFormView.vue') },
        { path: 'storefront/partners', component: lazy('views/PartnersView.vue') },
        { path: 'storefront/partners/create', component: lazy('views/PartnerFormView.vue') },
        { path: 'storefront/partners/:id/edit', component: lazy('views/PartnerFormView.vue') },
        { path: 'storefront/projects', component: lazy('views/ProjectsView.vue') },
        { path: 'storefront/projects/create', component: lazy('views/ProjectFormView.vue') },
        { path: 'storefront/projects/:id/edit', component: lazy('views/ProjectFormView.vue') },
        { path: 'storefront/faqs', component: lazy('views/FaqsView.vue') },
        { path: 'storefront/faqs/create', component: lazy('views/FaqFormView.vue') },
        { path: 'storefront/faqs/:id/edit', component: lazy('views/FaqFormView.vue') },
        { path: 'storefront/locations', component: lazy('views/LocationsView.vue') },
        { path: 'storefront/locations/create', component: lazy('views/LocationFormView.vue') },
        { path: 'storefront/locations/:id/edit', component: lazy('views/LocationFormView.vue') },
      ],
    },
    { path: '/:pathMatch(.*)*', component: lazy('views/NotFoundView.vue') },
  ]),
})

// First: start downloading the target's chunks now. The session check below can take a few round trips
// on a cold page load, and vue-router would otherwise only begin fetching the screen after it finished.
router.beforeEach((to) => {
  prefetchRoute(to)
})

router.beforeEach(authMiddleware)

// Last: the navigation passed every guard, so the shell may now stand a skeleton in for the screen
// whose chunk is still on its way. The two hooks below end that state, or turn it into the load error.
router.beforeEach(navigationAdmitted)
router.afterEach(navigationSettled)
router.onError(navigationFailed)

export default router
