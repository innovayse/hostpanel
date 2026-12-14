<template>
  <UiStack
    :as="UiStackTag.Header"
    gap="none"
    class="rd-glass sticky top-0 z-40 border-b transition-[box-shadow,border-color,background-color] duration-300"
    :class="scrolled ? 'shadow-sm border-rd-line [box-shadow:var(--rd-shadow-2)]' : 'border-transparent'"
    :data-scrolled="scrolled ? 'true' : 'false'"
    data-testid="layout-header"
  >
    <UiContainer class="w-full">
      <!-- The bar shrinks once the page scrolls, so the content gets the room back. -->
      <UiStack
        direction="row"
        align="center"
        gap="none"
        class="gap-3 transition-[height] duration-300 ease-out motion-reduce:transition-none xl:gap-6"
        :class="scrolled ? 'h-14 xl:h-16' : 'h-16 xl:h-[76px]'"
      >
        <!-- Brand: the operator's uploaded logo, or the mark beside the site name. -->
        <UiLink
          :to="localePath(SITE_HOME_PATH)"
          tone="inherit"
          :underline="false"
          class="flex min-h-11 min-w-0 shrink-0 items-center gap-2.5 rounded-lg text-rd-text focus-visible:ring-rd-accent"
          testid="layout-logo"
        >
          <!-- Logo image cap: intrinsically small UI, not page layout. -->
          <LogoLockup
            img-class="h-9 w-auto max-w-[160px] object-contain"
            mark-class="h-9 w-9"
            name-class="truncate text-lg font-bold tracking-tight"
          />
        </UiLink>

        <!-- Desktop navigation (1280px and up). -->
        <UiStack
          :as="UiStackTag.Nav"
          direction="row"
          align="center"
          justify="center"
          gap="none"
          class="hidden flex-auto xl:flex"
          :aria-label="t('nav.primary')"
          data-testid="layout-desktop-nav"
        >
          <!-- The entries sit in one segmented group, like the portal's tabs. -->
          <UiStack direction="row" align="center" gap="none" :class="[HEADER_NAV_GROUP, 'gap-0.5']">
          <template v-for="item in navItems" :key="item.key">
            <LayoutHeaderDropdown v-if="item.children" :item="item" :path="route.path" :active="item.key === activeKey" />
            <UiLink
              v-else
              :to="item.to"
              tone="inherit"
              :underline="false"
              :class="[HEADER_NAV_ITEM, item.key === activeKey ? HEADER_NAV_ACTIVE : HEADER_NAV_IDLE]"
              :aria-current="item.key === activeKey ? 'page' : undefined"
              :testid="`header-nav-${item.key}`"
            >
              {{ item.label }}
            </UiLink>
          </template>
          </UiStack>
        </UiStack>

        <!-- Desktop controls: preferences, cart, then the account or the sign-in pair. -->
        <UiStack direction="row" align="center" gap="none" class="ml-auto hidden gap-2 xl:flex" data-testid="layout-desktop-actions">
          <UiLanguageSwitcher :trigger-class="PICKER_CLASS" />
          <UiCurrencySwitcher :trigger-class="PICKER_CLASS" />
          <!-- Light/dark switch: hidden by the component when the operator turns the toggle off. -->
          <UiThemeToggle variant="bare" size="lg" :class="HEADER_CONTROL" />
          <LayoutCartButton />

          <!-- A hairline between the preferences and the account. -->
          <UiBlock as="span" aria-hidden="true" class="mx-1 h-6 w-px shrink-0 bg-rd-line" />

          <!-- The local account menu when signed in, the sign-in pair otherwise. -->
          <LayoutHeaderAccount v-if="isLoggedIn" />
          <template v-else>
            <!-- A plain anchor: under SSO the sign-in address is a server route the router cannot match. -->
            <UiButton
              variant="outline"
              size="md"
              :href="signInHref"
              data-testid="layout-sign-in"
            >
              {{ t('common.signIn') }}
            </UiButton>
            <UiButton
              variant="bare"
              size="md"
              :to="localePath(SITE_HOSTING_PATH)"
              class="rd-btn-brand h-10 rounded-[10px] px-4 text-sm font-semibold"
              data-testid="layout-get-started"
            >
              {{ t('common.getStarted') }}
            </UiButton>
          </template>
        </UiStack>

        <!-- Below 1280px: theme and cart (inside the menu on a phone), the account (avatar or sign-in) and the menu button. -->
        <UiStack direction="row" align="center" gap="none" class="ml-auto gap-2 xl:hidden">
          <UiThemeToggle variant="bare" size="lg" :class="[HEADER_CONTROL, 'max-sm:hidden']" />
          <LayoutCartButton class="max-sm:hidden" />
          <LayoutHeaderAccount v-if="isLoggedIn" />
          <!-- A plain anchor, as on desktop: under SSO the sign-in address is a server route. -->
          <UiButton
            v-else
            variant="bare"
            :href="signInHref"
            :aria-label="t('common.signIn')"
            :class="[HEADER_CONTROL, 'w-11 justify-center px-0 sm:w-10']"
            data-testid="layout-mobile-sign-in"
          >
            <LogIn :size="20" :stroke-width="2" aria-hidden="true" />
          </UiButton>
          <UiIconButton
            :icon="Menu"
            :label="t('nav.openMenu')"
            variant="bare"
            size="lg"
            :class="HEADER_CONTROL"
            aria-haspopup="dialog"
            :aria-expanded="menuOpen"
            testid="layout-mobile-toggle"
            @click="menuOpen = true"
          />
        </UiStack>
      </UiStack>
    </UiContainer>

    <!-- A brand-gradient hairline that fades in under the bar once the page scrolls. -->
    <UiDecor
      class="inset-x-0 bottom-[-1px] top-auto h-px bg-[image:var(--rd-grad)] transition-opacity duration-300"
      :class="scrolled ? 'opacity-60' : 'opacity-0'"
    />

    <LayoutHeaderDrawer v-model="menuOpen" :items="navItems" :path="route.path" />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * LayoutHeader: the classic template's site header.
 *
 * A frosted-glass bar (`rd-glass`) that shrinks and gains a hairline, a shadow and a brand-gradient edge once the
 * page scrolls, with one brand colour: the shared logo lockup, the catalogue-driven navigation
 * (Hosting as a dropdown of the plan groups including VPS and dedicated servers, Domains,
 * Products, Support), then language and currency pickers, theme toggle, cart and either the
 * account menu (signed in) or Sign in plus Get started (signed out). Every control shares one
 * height, radius and border (`utils/headerControl.ts`). Below 1280px the navigation and the
 * account move into a side drawer.
 */
import { storeToRefs } from 'pinia'
import { LogIn, Menu } from 'lucide-vue-next'
import LogoLockup from '~/components/LogoLockup.vue'
import LayoutCartButton from '~/components/layout/CartButton.vue'
import LayoutHeaderAccount from '~/components/layout/HeaderAccount.vue'
import LayoutHeaderDrawer from '~/components/layout/HeaderDrawer.vue'
import LayoutHeaderDropdown from '~/components/layout/HeaderDropdown.vue'
import { useAuthStore } from '~/stores/auth'
import { useCartStore } from '~/stores/cart'
import { useCatalogStore } from '~/stores/catalog'
import { HEADER_CONTROL, HEADER_NAV_ACTIVE, HEADER_NAV_GROUP, HEADER_NAV_IDLE, HEADER_NAV_ITEM } from '~/utils/headerControl'
import { activeHeaderKey, buildHeaderNav } from '~/utils/headerNav'
import { SITE_HOME_PATH, SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import { UiStackTag } from '~/utils/ui/enums'

/** Scroll distance (px) after which the bar gets its shadow. */
const SCROLL_SHADOW_THRESHOLD = 8

/** Frame of the language and currency triggers: the shared control with room for text. */
const PICKER_CLASS = `items-center gap-2 px-3 ${HEADER_CONTROL}`

/** Translate function. */
const { t } = useI18n()

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/** Current route; its path marks the current entry and a change closes the drawer. */
const route = useRoute()

/** Where "Sign in" goes under the configured auth mode. */
const { signInHref } = useAuthMode()

/** Whether a client is signed in. */
const { isLoggedIn } = storeToRefs(useAuthStore())

/** Cart store: its items are loaded from storage when the header mounts. */
const cartStore = useCartStore()

/** Catalogue store: the plan groups the navigation is built from. */
const catalogStore = useCatalogStore()

/** The catalogue's family groups and their products, which decide the navigation. */
const { familyGroups, familyProducts } = storeToRefs(catalogStore)

/** Whether the drawer is open. */
const menuOpen = ref(false)

/** Whether the page has scrolled far enough for the bar to carry a shadow. */
const scrolled = ref(false)

/** The navigation entries, rebuilt when the catalogue or the language changes. */
const navItems = computed(() => buildHeaderNav({
  t,
  localePath,
  groups: familyGroups.value,
  products: familyProducts.value,
}))

/** Key of the one entry that stands for the current page. */
const activeKey = computed(() => activeHeaderKey(route.path, navItems.value))

/** Records the scroll position for the bar's shadow. */
const handleScroll = (): void => {
  scrolled.value = window.scrollY > SCROLL_SHADOW_THRESHOLD
}

// Read during server rendering (the server awaits it and ships the state to the browser), so the
// Hosting dropdown entries are in the first paint. The store guard skips the read when a page has
// already loaded the families, so the catalogue is requested once.
useAsyncData('header:families', async () => {
  if (familyProducts.value.length === 0) {
    await catalogStore.loadFamilies()
  }
  return true
})

onMounted(() => {
  window.addEventListener('scroll', handleScroll, { passive: true })
  handleScroll()
  cartStore.init()
})

onBeforeUnmount(() => {
  window.removeEventListener('scroll', handleScroll)
})

// A client-side navigation leaves the drawer open over the new page otherwise.
watch(() => route.path, () => {
  menuOpen.value = false
})
</script>
