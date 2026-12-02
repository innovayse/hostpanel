<template>
  <UiStack gap="none" class="fixed inset-0 overflow-hidden bg-surface-base text-text-primary" data-testid="client-layout">
    <!-- Demo-mode notice; renders nothing outside a demo -->
    <LayoutDemoBanner />

    <!-- Full viewport, pinned to the viewport so the browser itself never scrolls -->
    <ClientLayoutTopBar
      :full-name="store.fullName"
      :first-name="store.user?.firstName"
      :last-name="store.user?.lastName"
      :email="store.user?.email"
      :nav-items="visibleNavItems"
      :sidebar-open="sidebarOpen"
      @toggle-sidebar="sidebarOpen = !sidebarOpen"
      @sign-out="handleLogout"
    />

    <!-- Body row: sidebar + main, fills the remaining height. Positioned, so the mobile drawer and
         its backdrop cover this row only and leave the banner and top bar (with the X) visible. -->
    <UiStack direction="row" gap="none" class="relative flex-1 overflow-hidden">
      <ClientLayoutSidebar
        :items="visibleNavItems"
        :open="sidebarOpen"
        :class="workspace ? 'lg:hidden' : ''"
        @close="sidebarOpen = false"
        @sign-out="handleLogout"
      />

      <!-- Mobile overlay backdrop -->
      <Transition
        enter-active-class="transition-opacity duration-200 ease-out"
        leave-active-class="transition-opacity duration-200 ease-in"
        enter-from-class="opacity-0"
        leave-to-class="opacity-0"
      >
        <UiBlock
          v-if="sidebarOpen"
          class="absolute inset-0 z-10 bg-overlay-backdrop lg:hidden"
          data-testid="client-sidebar-backdrop"
          @click="sidebarOpen = false"
        />
      </Transition>

      <!-- Main: only this scrolls -->
      <UiStack :as="UiStackTag.Main" gap="none" class="min-w-0 flex-1 overflow-y-auto">
        <!-- A workspace page fills the row itself, without the gutter. -->
        <UiBlock :class="workspace ? 'flex flex-1 flex-col md:min-h-0' : 'p-4 sm:p-6 lg:p-8'">
          <ClientVerifyEmailBanner class="mb-6" />
          <Suspense>
            <template #default>
              <slot />
            </template>
            <template #fallback>
              <UiSkeleton shape="block" class="min-h-[40dvh]" />
            </template>
          </Suspense>
        </UiBlock>
      </UiStack>
    </UiStack>

    <!-- Consent bar; its spacer shrinks the scrolling area so the bar never covers content -->
    <UiCookieBanner />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Layout of the signed-in client area: top bar, permission-filtered sidebar and the scrolling
 * page slot.
 *
 * The chrome itself lives in `components/client/layout/`; this file owns what spans it: which
 * links the visitor may see, whether the mobile drawer is open, and signing out.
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
  Wallet
} from 'lucide-vue-next'
import { Permission } from '~/types/permission'
import { useAuthStore } from '~/stores/auth'
import { useClientStore } from '~/stores/client'
import { usePluginsStore } from '~/stores/plugins'
import type { ClientNavItem } from '~/types/clientnavitem'
import { PluginPageLayout } from '~/types/pluginpagelayout'
import { pluginIcon } from '~/utils/plugins'
import { SITE_ANNOUNCEMENTS_PATH, SITE_KNOWLEDGEBASE_PATH } from '~/constants/siteRoutes'
import { UiStackTag } from '~/utils/ui/enums'

/** A sidebar link and the permission needed to see it. */
interface NavEntry extends ClientNavItem {
  /** Permission flag the visitor needs; {@link Permission.None} for everyone. */
  permission: number
}

/** Translator for the strings this file builds itself. */
const { t, locale } = useI18n()
/** Auth store; owns the requests, in-flight flags and refusal sentences this file renders. */
const authStore = useAuthStore()
/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()
/** Plugin store: the menu links plugins add, already filtered by the API to what the person may open. */
const pluginsStore = usePluginsStore()

/** The address, which tells whether the plugin page the store still holds is the one on screen. */
const route = useRoute()

/** Whether the page on screen is a plugin page declaring the workspace layout: full width, no side menu on a wide screen. */
const workspace = computed(() => {
  const page = pluginsStore.page
  // The route's parameter, never its path: outside the default language the path starts with the language.
  return page?.layout === PluginPageLayout.Workspace && route.params.plugin === page.pluginId
})

/** Whether the mobile sidebar drawer is open. */
const sidebarOpen = ref(false)

/** Loads the signed-in person and the plugin menu links once the layout is on screen. */
onMounted(async () => {
  // No `userLoaded` check: the store is the one authority on whether this needs a request,
  // and the flag read here answered "not loaded yet" for a request that was already on the
  // wire, which is how the same page load asked for the identity more than once.
  // Read together: the plugin index never waits for the identity, and a failed index only leaves its links out.
  await Promise.all([store.fetchUser(), pluginsStore.loadUi()])
})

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

/**
 * Signs the person out through the auth store, which ends the session here and, under SSO,
 * hands the browser to the identity provider's end-session page.
 *
 * @returns Nothing.
 */
const handleLogout = async (): Promise<void> => {
  await authStore.signOut()
}

// The API resolves plugin labels in the request's language, so the index is read again when the reader switches;
// otherwise the plugin links would keep the language the layout was first opened in.
watch(locale, () => pluginsStore.loadUi(true))
</script>
