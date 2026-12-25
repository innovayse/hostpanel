<template>
  <!-- One header for mobile and desktop, so the account menu exists once. Sticky glass over the scrolling page. -->
  <UiStack
    :as="UiStackTag.Header"
    direction="row"
    align="center"
    justify="between"
    gap="sm"
    class="rd-glass sticky top-0 z-30 h-16 flex-shrink-0 border-b px-4 transition-[border-color,box-shadow] duration-200 sm:px-6 lg:px-8"
    :class="scrolled ? 'border-rd-line shadow-[var(--rd-shadow-1)]' : 'border-transparent'"
    data-testid="client-topbar"
  >
    <!-- Left: the brand on a phone (the sidebar carries it on desktop), then the quick search. -->
    <UiStack direction="row" align="center" gap="sm" class="min-w-0 flex-1">
      <UiBlock class="min-w-0 shrink lg:hidden">
        <UiLink :to="localePath(CLIENT_DASHBOARD_PATH)" tone="inherit" :underline="false" testid="client-topbar-brand" class="flex min-h-11 min-w-0 max-w-full items-center gap-2">
          <LogoLockup img-class="h-8 w-auto max-w-full min-w-0 object-contain" mark-class="h-8 w-8 shrink-0" name-class="hidden text-lg font-bold sm:inline" />
        </UiLink>
      </UiBlock>
      <UiSearchTrigger
        :label="$t('rdShell.search.title')"
        :placeholder="$t('rdShell.search.trigger')"
        :shortcut="shortcut"
        class="!hidden min-w-0 max-w-[440px] flex-1 truncate md:!flex"
        testid="client-search-trigger"
        @click="$emit('openSearch')"
      />
    </UiStack>

    <!-- Right: search on a phone, order, the preferences, the bell, the welcome line and the account. -->
    <UiStack direction="row" align="center" gap="xs" class="min-w-0 flex-shrink-0 lg:gap-2">
      <UiIconButton
        :icon="Search"
        :label="$t('rdShell.search.title')"
        variant="ghost"
        class="shrink-0 md:hidden"
        :size="UiSize.Lg"
        testid="client-search-trigger-mobile"
        @click="$emit('openSearch')"
      />
      <UiButton
        variant="bare"
        :to="localePath(CLIENT_ORDER_PATH)"
        class="hidden h-9 items-center gap-1.5 rounded-[10px] border border-rd-line-strong bg-rd-surface px-3 text-[13px] font-semibold text-rd-text transition hover:border-rd-faint hover:shadow-[var(--rd-shadow-1)] sm:inline-flex"
        data-testid="client-topbar-order"
      >
        <Plus :size="15" :stroke-width="2.2" aria-hidden="true" />
        {{ $t('rdShell.topbar.order') }}
      </UiButton>
      <!-- Desktop only: language switcher, then the theme switch right before the bell -->
      <UiStack direction="row" align="center" gap="sm" class="hidden lg:flex">
        <UiLanguageSwitcher />
        <UiThemeSwitch />
      </UiStack>
      <ClientLayoutNotificationsMenu :items="notifications" :status="notificationsStatus" @retry="$emit('retryNotifications')" />
      <UiText :as="UiTextTag.Span" size="sm" tone="muted" truncate class="hidden max-w-[180px] xl:block">
        {{ $t('client.nav.welcomeBack') }}
        <UiText :as="UiTextTag.Span" size="sm" weight="medium" data-testid="client-topbar-name">{{ fullName }}</UiText>
      </UiText>
      <!-- Account control: always visible, mobile needs account switching too. -->
      <ClientLayoutAccountMenu
        :first-name="firstName"
        :last-name="lastName"
        :email="email"
        :items="navItems"
        @sign-out="$emit('signOut')"
      />
      <!-- Hamburger: mobile only -->
      <UiIconButton
        :icon="sidebarOpen ? X : Menu"
        :label="$t('client.nav.toggleMenu')"
        variant="ghost"
        class="lg:hidden"
        :aria-expanded="sidebarOpen"
        :size="UiSize.Lg"
        testid="client-menu-toggle"
        @click="$emit('toggleSidebar')"
      />
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * The client area's top bar: frosted glass that sticks over the scrolling page and draws its hairline once the page has
 * scrolled. On the left the quick-search field (⌘K); on the right the order shortcut, language and theme, the
 * notifications bell, the welcome line, the account menu and, on a phone, the brand and the menu button.
 */
import { Menu, Plus, Search, X } from 'lucide-vue-next'
import { CLIENT_DASHBOARD_PATH, CLIENT_ORDER_PATH } from '~/constants/clientRoutes'
import type { ClientNavItem } from '~/types/clientnavitem'
import type { NotificationsStatus, ShellNotification } from '~/components/client/layout/NotificationsMenu.vue'
import LogoLockup from '~/components/LogoLockup.vue'
import { UiSize, UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Props of ClientLayoutTopBar. */
interface Props {
  /** Full name of the signed-in person. */
  fullName: string
  /** Given name, for the local account menu; empty while the profile loads. */
  firstName?: string
  /** Family name, for the local account menu; empty while the profile loads. */
  lastName?: string
  /** E-mail address, for the local account menu; empty while the profile loads. */
  email?: string
  /** Links of the local account menu, already filtered by the person's permissions. */
  navItems?: ClientNavItem[]
  /** Whether the mobile sidebar is open, so the button shows a cross. */
  sidebarOpen: boolean
  /** What needs the person, for the bell. */
  notifications?: ShellNotification[]
  /** Whether the figures behind the bell are known, so an empty bell says "all quiet" only once they are. */
  notificationsStatus?: NotificationsStatus
  /** Whether the page under the bar has scrolled, so the bar draws its hairline. */
  scrolled?: boolean
}

withDefaults(defineProps<Props>(), {
  firstName: '',
  lastName: '',
  email: '',
  navItems: () => [],
  notifications: () => [],
  notificationsStatus: 'ready',
  scrolled: false,
})

/** Events of ClientLayoutTopBar. */
defineEmits<{
  /** The mobile menu button was pressed. */
  toggleSidebar: []
  /** The person chose Sign out in the local account menu. */
  signOut: []
  /** The person asked for the quick search. */
  openSearch: []
  /** The person asked to read the bell's figures again after they failed. */
  retryNotifications: []
}>()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** The key hint of the quick search: ⌘K on a Mac, Ctrl K elsewhere; decided after mount, the server cannot know. */
const shortcut = ref('Ctrl K')

onMounted(() => {
  if (/Mac|iPhone|iPad/.test(navigator.platform || navigator.userAgent)) {
    shortcut.value = '⌘K'
  }
})
</script>
