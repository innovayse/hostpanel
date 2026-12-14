<template>
  <!--
    Mobile: an overlay anchored to the body row under the top bar, so it opens below the demo banner and the top bar
    (with its close button) instead of over them. While closed it is `inert`, so its links leave the tab order and the
    accessibility tree. Desktop: a full-height column beside the page that can fold down to its icons.
  -->
  <UiStack
    ref="asideRef"
    :as="UiStackTag.Aside"
    gap="none"
    class="absolute bottom-0 left-0 top-16 z-20 w-64 max-w-[85vw] border-r border-rd-line bg-rd-surface transition-[transform,width] duration-300 ease-out lg:relative lg:top-auto lg:bottom-auto lg:z-auto lg:max-w-none lg:flex-shrink-0 lg:translate-x-0"
    :class="[open ? 'translate-x-0 shadow-elevation-overlay lg:shadow-none' : '-translate-x-full', collapsed ? 'lg:w-[76px]' : 'lg:w-[252px]']"
    :inert="closedDrawer"
    :aria-label="$t('rdShell.nav.main')"
    data-testid="client-sidebar"
  >
    <!-- Brand: the top bar carries it on a phone, so the column draws it from `lg` up only. -->
    <UiLink
      :to="CLIENT_DASHBOARD_PATH"
      tone="inherit"
      :underline="false"
      testid="client-sidebar-logo"
      class="hidden h-16 flex-shrink-0 items-center gap-2.5 px-5 lg:flex"
      :class="collapsed ? 'lg:justify-center lg:px-0' : ''"
    >
      <LogoLockup
        img-class="h-8 w-auto object-contain"
        mark-class="h-8 w-8 rounded-[9px] shadow-[var(--rd-glow)]"
        :name-class="collapsed ? 'sr-only' : 'font-display text-[17px] font-bold tracking-tight'"
      />
    </UiLink>

    <!-- Navigation: grouped, scrolls when the links overflow; the gradient marker slides to the active link. -->
    <UiStack :as="UiStackTag.Nav" gap="none" class="min-h-0 flex-1 overflow-y-auto overflow-x-hidden px-3 pb-4 pt-3 lg:pt-1">
      <UiBlock ref="navInnerRef" class="relative">
        <UiBlock v-show="inkVisible" as="span" class="rd-nav-ink -left-3" :style="inkStyle" aria-hidden="true" />
        <UiBlock v-for="group in groups" :key="group.key" class="mb-3 flex flex-col gap-0.5 last:mb-0">
          <UiText
            :as="UiTextTag.P"
            size="inherit"
            tone="inherit"
            weight="semibold"
            class="px-3 pb-1 pt-2 text-xs uppercase tracking-normal sm:text-[11px] sm:tracking-[0.07em] text-rd-faint transition-opacity duration-200"
            :class="collapsed ? 'lg:h-px lg:overflow-hidden lg:p-0 lg:opacity-0' : ''"
          >
            {{ group.title }}
          </UiText>
          <ClientLayoutNavItem
            v-for="item in group.items"
            :key="item.to"
            :item="item"
            :active="isActive(item.to)"
            :collapsed="collapsed"
            :badge="badges[item.to] ?? null"
            @navigate="emit('close')"
          />
        </UiBlock>
      </UiBlock>
    </UiStack>

    <!-- Documentation link: shown only when docsUrl is configured -->
    <UiStack v-if="docsUrl" gap="none" class="flex-shrink-0 border-t border-rd-line px-3 py-2">
      <UiButton
        variant="ghost"
        :href="docsUrl"
        target="_blank"
        rel="noopener noreferrer"
        full-width
        class="!justify-start gap-3"
        :class="collapsed ? 'lg:!justify-center' : ''"
        :hint="collapsed ? $t('client.nav.documentation') : undefined"
        data-testid="client-nav-documentation"
      >
        <BookOpen :size="18" :stroke-width="1.9" aria-hidden="true" />
        <UiBlock as="span" :class="collapsed ? 'lg:sr-only' : ''">{{ $t('client.nav.documentation') }}</UiBlock>
      </UiButton>
    </UiStack>

    <!-- Theme and language on one row: the top bar carries them from `lg` up, so on a phone they live here -->
    <UiStack direction="row" align="center" gap="sm" class="flex-shrink-0 border-t border-rd-line px-3 py-3 lg:hidden" data-testid="client-sidebar-preferences">
      <UiThemeSwitch testid="client-sidebar-theme" class="relative shrink-0 before:absolute before:inset-x-0 before:-inset-y-1 before:content-[''] sm:before:hidden" />
      <UiLanguageSwitcher layout="responsive" class="min-w-0 flex-1" />
    </UiStack>

    <!-- Who is signed in, sign out, and the fold control. -->
    <UiStack gap="xs" class="flex-shrink-0 border-t border-rd-line p-3">
      <UiStack
        v-if="displayName"
        direction="row"
        align="center"
        gap="sm"
        class="rounded-xl border border-rd-line p-2.5"
        :class="collapsed ? 'lg:justify-center lg:border-transparent lg:p-0' : ''"
        data-testid="client-sidebar-me"
      >
        <UiAvatar :first-name="firstName" :last-name="lastName" :email="email" size="sm" />
        <UiBlock class="min-w-0 flex-1" :class="collapsed ? 'lg:hidden' : ''">
          <UiText :as="UiTextTag.P" size="inherit" tone="inherit" weight="semibold" truncate class="text-[13px] text-rd-text">{{ displayName }}</UiText>
          <UiText v-if="email" :as="UiTextTag.P" size="xs" tone="inherit" truncate class="text-rd-faint">{{ email }}</UiText>
        </UiBlock>
      </UiStack>
      <UiStack direction="row" gap="xs" :class="collapsed ? 'lg:flex-col' : ''">
        <UiButton
          variant="ghost"
          class="min-w-0 flex-1 !justify-start gap-3 hover:!text-rd-bad"
          :class="collapsed ? 'lg:!justify-center' : ''"
          :hint="collapsed ? $t('common.signOut') : undefined"
          data-testid="client-sign-out"
          @click="emit('signOut')"
        >
          <LogOut :size="18" :stroke-width="1.9" aria-hidden="true" />
          <UiBlock as="span" :class="collapsed ? 'lg:sr-only' : ''">{{ $t('common.signOut') }}</UiBlock>
        </UiButton>
        <UiIconButton
          :icon="collapsed ? PanelLeftOpen : PanelLeftClose"
          :label="collapsed ? $t('rdShell.nav.expand') : $t('rdShell.nav.collapse')"
          variant="ghost"
          class="hidden lg:inline-flex"
          testid="client-sidebar-collapse"
          @click="emit('toggleCollapse')"
        />
      </UiStack>
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * The client area's left navigation: the brand, the permitted links in groups (overview, services, billing, help,
 * apps from plugins, account) with their counts, the signed-in person and sign-out.
 *
 * A gradient marker slides along the edge to the active link, and the column folds down to its icons on desktop (the
 * layout keeps that choice). On mobile it is a drawer under the top bar that traps focus, closes on Escape and locks
 * the page scroll while open.
 */
import type { ComponentPublicInstance } from 'vue'
import { BookOpen, LogOut, PanelLeftClose, PanelLeftOpen } from 'lucide-vue-next'
import { useMediaQuery, useMounted, useResizeObserver } from '@vueuse/core'
import { CLIENT_ACCOUNT_PATH, CLIENT_CREDIT_NOTES_PATH, CLIENT_CREDIT_PATH, CLIENT_DASHBOARD_PATH, CLIENT_DOMAINS_PATH, CLIENT_EMAILS_PATH, CLIENT_INVOICES_PATH, CLIENT_SERVICES_PATH, CLIENT_TICKETS_PATH } from '~/constants/clientRoutes'
import { SITE_ANNOUNCEMENTS_PATH, SITE_KNOWLEDGEBASE_PATH } from '~/constants/siteRoutes'
import { DESKTOP_MEDIA_QUERY } from '~/constants/uiDefaults'
import { useOverlay } from '~/utils/ui/overlay'
import type { ClientNavItem } from '~/types/clientnavitem'
import type { NavBadge } from '~/components/client/layout/NavItem.vue'
import LogoLockup from '~/components/LogoLockup.vue'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Props of ClientLayoutSidebar. */
interface Props {
  /** The links to show, already filtered by the visitor's permissions. */
  items: ClientNavItem[]
  /** Whether the mobile drawer is slid in; always visible on desktop. */
  open: boolean
  /** Whether the desktop column is folded down to its icons. */
  collapsed?: boolean
  /** Counts shown beside links, by link target. */
  badges?: Record<string, NavBadge>
  /** Given name of the signed-in person; empty while the profile loads. */
  firstName?: string
  /** Family name of the signed-in person. */
  lastName?: string
  /** E-mail of the signed-in person. */
  email?: string
}

/** A titled group of links. */
interface NavGroup {
  /** Stable key of the group. */
  key: string
  /** Translated heading. */
  title: string
  /** The links of the group, in the order the layout gave them. */
  items: ClientNavItem[]
}

/** Props of the sidebar; `open` also drives the focus trap and scroll lock. */
const props = withDefaults(defineProps<Props>(), {
  collapsed: false,
  badges: () => ({}),
  firstName: '',
  lastName: '',
  email: '',
})

/** Events of ClientLayoutSidebar. */
const emit = defineEmits<{
  /** The drawer should close (a link was followed or Escape was pressed). */
  close: []
  /** The visitor asked to sign out. */
  signOut: []
  /** The visitor asked to fold or unfold the desktop column. */
  toggleCollapse: []
}>()

/** Translator for the group headings. */
const { t } = useI18n()

/** Documentation URL from runtime config; empty when the docs site is not configured. */
const { public: { docsUrl } } = useRuntimeConfig()

/** Which group each known section belongs to; a link not listed here (a plugin page) goes to `apps`. */
const GROUP_OF: Record<string, string> = {
  [CLIENT_DASHBOARD_PATH]: 'overview',
  [CLIENT_SERVICES_PATH]: 'services',
  [CLIENT_DOMAINS_PATH]: 'services',
  [CLIENT_EMAILS_PATH]: 'services',
  [CLIENT_INVOICES_PATH]: 'billing',
  [CLIENT_CREDIT_PATH]: 'billing',
  [CLIENT_CREDIT_NOTES_PATH]: 'billing',
  [CLIENT_TICKETS_PATH]: 'help',
  [SITE_ANNOUNCEMENTS_PATH]: 'help',
  [SITE_KNOWLEDGEBASE_PATH]: 'help',
  [CLIENT_ACCOUNT_PATH]: 'account',
}

/** Order of the groups down the column; plugin apps sit right before the account, as the layout orders them. */
const GROUP_ORDER: readonly string[] = ['overview', 'services', 'billing', 'help', 'apps', 'account']

/** The drawer component; its root element traps focus and holds the page scroll lock while open on mobile. */
const asideRef = ref<ComponentPublicInstance | null>(null)

/** The positioned box around the groups (a UiBlock), which the marker is placed in. */
const navInnerRef = ref<ComponentPublicInstance | null>(null)

/** The element of that box. */
const navInner = computed<HTMLElement | null>(() => (navInnerRef.value?.$el as HTMLElement | undefined) ?? null)

/** Where the marker sits and how tall it is, in pixels; null hides it. */
const ink = ref<{ top: number, height: number } | null>(null)

useOverlay(() => props.open, () => emit('close'), () => (asideRef.value?.$el as HTMLElement | undefined) ?? null)

/** Whether the screen is wide enough for the sidebar to be a column; the drawer and its closed state exist below it only. */
const isDesktop = useMediaQuery(DESKTOP_MEDIA_QUERY)

/** Whether the page has mounted; the server knows no screen width, so it renders the sidebar without `inert` and the client decides. */
const mounted = useMounted()

/** Whether the sidebar is a closed drawer, taken out of the tab order and the accessibility tree. */
const closedDrawer = computed(() => mounted.value && !props.open && !isDesktop.value)

/** The current route, read for its query and path. */
const route = useRoute()

/** Prefixes a path with the reader's language, as the links themselves are. */
const localePath = useLocalePath()

/** Name shown at the foot; empty while the profile loads. */
const displayName = computed(() => [props.firstName, props.lastName].filter(Boolean).join(' '))

/** The links in their groups, empty groups left out. */
const groups = computed<NavGroup[]>(() => {
  const byKey = new Map<string, ClientNavItem[]>()
  for (const item of props.items) {
    const key = GROUP_OF[item.to] ?? 'apps'
    byKey.set(key, [...(byKey.get(key) ?? []), item])
  }
  return GROUP_ORDER
    .filter(key => (byKey.get(key)?.length ?? 0) > 0)
    .map(key => ({ key, title: t(`rdShell.nav.groups.${key}`), items: byKey.get(key) ?? [] }))
})

/** Whether the marker is drawn: once a link is active and measured. */
const inkVisible = computed(() => ink.value !== null)

/** The marker's place as the custom properties `.rd-nav-ink` reads. */
const inkStyle = computed(() => ({
  '--rd-ink-top': `${ink.value?.top ?? 0}px`,
  '--rd-ink-h': `${ink.value?.height ?? 0}px`,
}))

/**
 * Whether a link's section contains the current route.
 *
 * @param path - The link target, without the language prefix.
 * @returns True for the page itself and everything below it.
 */
const isActive = (path: string): boolean => {
  const target = localePath(path)
  return route.path === target || route.path.startsWith(`${target}/`)
}

/**
 * Measures the active link and moves the marker to it; hides the marker when no link is active.
 *
 * @returns Nothing.
 */
const placeInk = (): void => {
  const box = navInner.value
  const active = box?.querySelector<HTMLElement>('[aria-current="page"]')
  if (!box || !active) {
    ink.value = null
    return
  }
  const inset = 8
  ink.value = { top: active.offsetTop + inset, height: Math.max(0, active.offsetHeight - inset * 2) }
}

onMounted(() => {
  nextTick(placeInk)
})

useResizeObserver(navInner, () => placeInk())

watch([() => route.path, () => props.items, () => props.collapsed], () => {
  nextTick(placeInk)
})
</script>
