<template>
  <UiStack gap="none" class="rd-page fixed inset-0 overflow-hidden bg-surface-base text-text-primary" data-testid="client-layout">
    <!-- Demo-mode notice; renders nothing outside a demo -->
    <LayoutDemoBanner />

    <!-- Body row: sidebar + the column with the top bar and the page. Positioned, so the mobile drawer and its backdrop
         cover this row under the top bar and leave the banner and the top bar (with the X) visible. -->
    <UiStack direction="row" gap="none" class="relative min-h-0 flex-1 overflow-hidden">
      <ClientLayoutSidebar
        :items="visibleNavItems"
        :open="sidebarOpen"
        :collapsed="collapsed"
        :badges="navBadges"
        :first-name="store.user?.firstName"
        :last-name="store.user?.lastName"
        :email="store.user?.email"
        :class="workspace ? 'lg:hidden' : ''"
        @close="sidebarOpen = false"
        @sign-out="handleLogout"
        @toggle-collapse="toggleCollapsed"
      />

      <!-- Mobile overlay backdrop, under the top bar -->
      <Transition
        enter-active-class="transition-opacity duration-200 ease-out"
        leave-active-class="transition-opacity duration-200 ease-in"
        enter-from-class="opacity-0"
        leave-to-class="opacity-0"
      >
        <UiBlock
          v-if="sidebarOpen"
          class="absolute inset-x-0 bottom-0 top-16 z-10 bg-overlay-backdrop backdrop-blur-[2px] lg:hidden"
          data-testid="client-sidebar-backdrop"
          @click="sidebarOpen = false"
        />
      </Transition>

      <UiStack gap="none" class="min-h-0 min-w-0 flex-1">
        <!-- Full width over the page, pinned while only the page scrolls -->
        <ClientLayoutTopBar
          :full-name="store.fullName"
          :first-name="store.user?.firstName"
          :last-name="store.user?.lastName"
          :email="store.user?.email"
          :nav-items="visibleNavItems"
          :sidebar-open="sidebarOpen"
          :notifications="notifications"
          :notifications-status="notificationsStatus"
          :scrolled="scrolled"
          @toggle-sidebar="sidebarOpen = !sidebarOpen"
          @sign-out="handleLogout"
          @open-search="searchOpen = true"
          @retry-notifications="summaryStore.load()"
        />

        <!-- Main: only this scrolls -->
        <UiStack :as="UiStackTag.Main" gap="none" class="min-h-0 min-w-0 flex-1 overflow-y-auto" @scroll.passive="onScroll">
          <!-- A workspace page fills the row itself, without the gutter. -->
          <UiBlock :class="workspace ? 'flex flex-1 flex-col md:min-h-0' : 'w-full p-4 sm:p-6 lg:p-8'">
            <ClientVerifyEmailBanner class="mb-6" />
            <Suspense>
              <template #default>
                <slot />
              </template>
              <template #fallback>
                <UiStack gap="md" data-testid="client-page-skeleton">
                  <UiBlock class="rd-shimmer h-28 rounded-2xl" />
                  <UiBlock class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
                    <UiBlock v-for="index in 4" :key="index" class="rd-shimmer h-24 rounded-2xl" />
                  </UiBlock>
                  <UiBlock class="rd-shimmer min-h-[30dvh] rounded-2xl" />
                </UiStack>
              </template>
            </Suspense>
          </UiBlock>
        </UiStack>
      </UiStack>
    </UiStack>

    <!-- The cart panel: ordering from the client area opens it here, as it does on the storefront -->
    <LayoutCartDrawer />

    <!-- Quick search (⌘K / Ctrl+K) over the permitted sections -->
    <ClientLayoutCommandPalette v-model="searchOpen" :items="visibleNavItems" />

    <!-- Consent bar; its spacer shrinks the scrolling area so the bar never covers content -->
    <UiCookieBanner />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Layout of the signed-in client area: a full-height sidebar that folds to icons, a sticky glass top bar with quick
 * search and notifications, and the scrolling page slot.
 *
 * The chrome itself lives in `components/client/layout/`; this file owns what spans it: which links the visitor may
 * see and their counts, whether the mobile drawer, the quick search and the folded sidebar are on, what the bell
 * lists, and signing out.
 */
import { CLIENT_ACCOUNT_PATH, CLIENT_CREDIT_NOTES_PATH, CLIENT_CREDIT_PATH, CLIENT_DASHBOARD_PATH, CLIENT_DOMAINS_PATH, CLIENT_INVOICES_PATH, CLIENT_SERVICES_PATH, CLIENT_TICKETS_PATH } from '~/constants/clientRoutes'
import {
  LayoutDashboard,
  Server,
  Globe,
  FileMinus,
  FileText,
  MessageSquare,
  UserCog,
  Megaphone,
  BookOpen,
  Wallet,
  Receipt,
  Wrench,
} from 'lucide-vue-next'
import { Permission } from '~/types/permission'
import { useAuthStore } from '~/stores/auth'
import { useClientStore } from '~/stores/client'
import { usePluginsStore } from '~/stores/plugins'
import type { ClientNavItem } from '~/types/clientnavitem'
import type { NavBadge } from '~/components/client/layout/NavItem.vue'
import type { NotificationsStatus, ShellNotification } from '~/components/client/layout/NotificationsMenu.vue'
import { PluginPageLayout } from '~/types/pluginpagelayout'
import { pluginIcon } from '~/utils/plugins'
import { SITE_ANNOUNCEMENTS_PATH, SITE_KNOWLEDGEBASE_PATH } from '~/constants/siteRoutes'
import { UiStackTag } from '~/utils/ui/enums'
import { usePortalSummaryStore } from '~/stores/portalSummary'

/** A sidebar link and the permission needed to see it. */
interface NavEntry extends ClientNavItem {
  /** Permission flag the visitor needs; {@link Permission.None} for everyone. */
  permission: number
}

/** Cookie that keeps the folded sidebar across visits; a cookie, so the server draws the same width. */
const COLLAPSED_COOKIE = 'hp-client-sidebar-collapsed'

/** How far the page scrolls before the top bar draws its hairline, in pixels. */
const SCROLLED_AT = 4

/** Translator for the strings this file builds itself. */
const { t, locale } = useI18n()
/** Auth store; owns the requests, in-flight flags and refusal sentences this file renders. */
const authStore = useAuthStore()
/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()
/** Plugin store: the menu links plugins add, already filtered by the API to what the person may open. */
const pluginsStore = usePluginsStore()
/** Summary store: the counts behind the bell and the side menu's badges, read once for every page. */
const summaryStore = usePortalSummaryStore()

/** The address, which tells whether the plugin page the store still holds is the one on screen. */
const route = useRoute()

/** The folded-sidebar choice as stored; `'1'` folded. */
const collapsedCookie = useCookie<string | null>(COLLAPSED_COOKIE, { sameSite: 'lax', maxAge: 60 * 60 * 24 * 365 })

/** Whether the page is a plugin page declaring the workspace layout: full width, no side menu on a wide screen. */
const workspace = computed(() => {
  const page = pluginsStore.page
  // The route's parameter, never its path: outside the default language the path starts with the language.
  return page?.layout === PluginPageLayout.Workspace && route.params.plugin === page.pluginId
})

/** Whether the mobile sidebar drawer is open. */
const sidebarOpen = ref(false)

/** Whether the quick search is open. */
const searchOpen = ref(false)

/** Whether the page has scrolled under the top bar. */
const scrolled = ref(false)

/** Whether the desktop sidebar is folded to its icons. */
const collapsed = computed(() => collapsedCookie.value === '1')

/** Every sidebar link with the permission that unlocks it. */
const navItems = computed<NavEntry[]>(() => [
  { to: CLIENT_DASHBOARD_PATH, label: t('client.nav.dashboard'), icon: LayoutDashboard, permission: Permission.None },
  { to: CLIENT_SERVICES_PATH, label: t('client.nav.services'), icon: Server, permission: Permission.ViewProductsServices },
  { to: CLIENT_DOMAINS_PATH, label: t('client.nav.domains'), icon: Globe, permission: Permission.ViewDomains },
  { to: CLIENT_INVOICES_PATH, label: t('client.nav.invoices'), icon: FileText, permission: Permission.ViewPayInvoices },
  { to: CLIENT_CREDIT_PATH, label: t('client.nav.credit'), icon: Wallet, permission: Permission.ViewPayInvoices },
  { to: CLIENT_CREDIT_NOTES_PATH, label: t('client.nav.creditNotes'), icon: FileMinus, permission: Permission.ViewPayInvoices },
  { to: CLIENT_TICKETS_PATH, label: t('client.nav.support'), icon: MessageSquare, permission: Permission.ViewOpenSupportTickets },
  { to: SITE_ANNOUNCEMENTS_PATH, label: t('announcements.title'), icon: Megaphone, permission: Permission.None },
  { to: SITE_KNOWLEDGEBASE_PATH, label: t('kb.title'), icon: BookOpen, permission: Permission.None },
  { to: CLIENT_ACCOUNT_PATH, label: t('client.nav.account'), icon: UserCog, permission: Permission.None }
])

/**
 * The links plugins add. The API already left out what the person may not open, so they carry no
 * permission of their own here.
 */
const pluginNavItems = computed<ClientNavItem[]>(() => pluginsStore.menu.map(link => ({
  to: link.url,
  label: link.label,
  icon: pluginIcon(link.icon)
})))

/**
 * Nav items filtered by what the signed-in person may do, by the same rule as the actions behind
 * them, with the plugins' links before the account link.
 */
const visibleNavItems = computed(() => {
  const permitted = navItems.value.filter((item) => store.mayDo(item.permission))
  const account = permitted.findIndex(item => item.to === CLIENT_ACCOUNT_PATH)
  const at = account === -1 ? permitted.length : account
  return [...permitted.slice(0, at), ...pluginNavItems.value, ...permitted.slice(at)]
})

/** Unpaid invoices from the summary; 0 until read or where the person may not see invoices. */
const unpaidCount = computed(() => summaryStore.summary?.unpaidInvoices ?? 0)

/** Services ordered but not set up yet, from the summary. */
const setupCount = computed(() => summaryStore.summary?.servicesAwaitingSetup ?? 0)

/** Domains past or close to expiry, from the summary. */
const expiringCount = computed(() => summaryStore.summary?.domainsExpiringSoon ?? 0)

/** Tickets that are not closed, from the summary. */
const openTicketCount = computed(() => summaryStore.summary?.openTickets ?? 0)

/** Counts beside the links, from the summary the layout reads on mount, so they do not depend on the page. */
const navBadges = computed<Record<string, NavBadge>>(() => {
  const badges: Record<string, NavBadge> = {}
  const services = summaryStore.summary?.services ?? 0
  const domains = summaryStore.summary?.domains ?? 0
  if (services) {
    badges[CLIENT_SERVICES_PATH] = { label: String(services), tone: setupCount.value ? 'warn' : 'neutral' }
  }
  if (domains) {
    badges[CLIENT_DOMAINS_PATH] = { label: String(domains), tone: expiringCount.value ? 'warn' : 'neutral' }
  }
  if (unpaidCount.value) {
    badges[CLIENT_INVOICES_PATH] = { label: String(unpaidCount.value), tone: 'warn' }
  }
  if (openTicketCount.value) {
    badges[CLIENT_TICKETS_PATH] = { label: String(openTicketCount.value), tone: 'neutral' }
  }
  return badges
})

/** Whether the bell's figures are known: an empty bell says "all quiet" only after a successful read. */
const notificationsStatus = computed<NotificationsStatus>(() => {
  if (summaryStore.error) {
    return 'error'
  }
  return summaryStore.loaded ? 'ready' : 'loading'
})

/** What the bell lists, most pressing first; only the sections the person may see. */
const notifications = computed<ShellNotification[]>(() => {
  const list: ShellNotification[] = []
  if (unpaidCount.value && store.mayDo(Permission.ViewPayInvoices)) {
    list.push({ key: 'unpaid', label: t('rdShell.topbar.unpaid', { count: unpaidCount.value }), to: CLIENT_INVOICES_PATH, icon: Receipt, toneClass: 'bg-tint-yellow text-status-yellow' })
  }
  if (setupCount.value && store.mayDo(Permission.ViewProductsServices)) {
    list.push({ key: 'setup', label: t('rdShell.topbar.setup', { count: setupCount.value }), to: CLIENT_SERVICES_PATH, icon: Wrench, toneClass: 'bg-tint-blue text-status-blue' })
  }
  if (expiringCount.value && store.mayDo(Permission.ViewDomains)) {
    list.push({ key: 'expiring', label: t('rdShell.topbar.expiring', { count: expiringCount.value }), to: CLIENT_DOMAINS_PATH, icon: Globe, toneClass: 'bg-tint-yellow text-status-yellow' })
  }
  if (openTicketCount.value && store.mayDo(Permission.ViewOpenSupportTickets)) {
    list.push({ key: 'tickets', label: t('rdShell.topbar.openTickets', { count: openTicketCount.value }), to: CLIENT_TICKETS_PATH, icon: MessageSquare, toneClass: 'bg-tint-blue text-status-blue' })
  }
  return list
})

/**
 * Folds or unfolds the desktop sidebar and remembers the choice.
 *
 * @returns Nothing.
 */
const toggleCollapsed = (): void => {
  collapsedCookie.value = collapsed.value ? null : '1'
}

/**
 * Notes whether the page has scrolled, so the top bar draws its hairline.
 *
 * @param event - The scroll of the main column.
 * @returns Nothing.
 */
const onScroll = (event: Event): void => {
  scrolled.value = (event.target as HTMLElement).scrollTop > SCROLLED_AT
}

/**
 * Opens the quick search on ⌘K / Ctrl+K anywhere in the client area.
 *
 * @param event - The key press.
 * @returns Nothing.
 */
const onKeydown = (event: KeyboardEvent): void => {
  if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'k') {
    event.preventDefault()
    searchOpen.value = !searchOpen.value
  }
}

/**
 * Signs the person out through the auth store, which ends the session here and, under SSO,
 * hands the browser to the identity provider's end-session page.
 *
 * @returns Nothing.
 */
const handleLogout = async (): Promise<void> => {
  await authStore.signOut()
}

/** Loads the signed-in person and the plugin menu links once the layout is on screen, and listens for ⌘K. */
onMounted(async () => {
  document.addEventListener('keydown', onKeydown)
  // No `userLoaded` check: the store is the one authority on whether this needs a request,
  // and the flag read here answered "not loaded yet" for a request that was already on the
  // wire, which is how the same page load asked for the identity more than once.
  // Read together: the plugin index never waits for the identity, and a failed index only leaves its links out.
  // The summary follows the identity only: it needs to know whether the person has a client record.
  await Promise.all([store.fetchUser().then(() => summaryStore.load()), pluginsStore.loadUi()])
})

onUnmounted(() => {
  document.removeEventListener('keydown', onKeydown)
})

// The API resolves plugin labels in the request's language, so the index is read again when the reader switches;
// otherwise the plugin links would keep the language the layout was first opened in.
watch(locale, () => pluginsStore.loadUi(true))

// A new page starts at its top, so the bar starts without its hairline.
watch(() => route.path, () => {
  scrolled.value = false
})
</script>
