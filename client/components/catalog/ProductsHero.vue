<template>
  <CatalogRdHero
    :eyebrow="$t('products.hero.badge')"
    :title="$t('products.hero.headline1')"
    :accent="$t('products.hero.headline2')"
    :subtitle="$t('products.hero.subtitle')"
    :trust-badges="trustBadges"
    testid="products-hero"
  >
    <!-- Calls to action -->
    <UiStack :gap="UiGap.Sm" class="sm:flex-row">
      <UiButton
        :variant="UiButtonVariant.Bare"
        :size="UiSize.Lg"
        class="rd-btn-brand group w-full rounded-xl px-6 sm:w-auto"
        data-testid="products-hero-view"
        @click="scrollToProducts"
      >
        {{ $t('products.hero.cta.viewProducts') }}
        <ArrowDown :size="18" :stroke-width="2" class="ml-2 transition-transform group-hover:translate-y-0.5" />
      </UiButton>

      <UiButton
        :variant="UiButtonVariant.Bare"
        :size="UiSize.Lg"
        :to="localePath(SITE_HOSTING_PATH)"
        class="rd-chip w-full !min-h-[48px] justify-center !px-6 !text-sm sm:w-auto"
        data-testid="products-hero-compare"
      >
        <Server :size="18" :stroke-width="2" />
        {{ $t('products.hero.cta.comparePlans') }}
      </UiButton>
    </UiStack>
  </CatalogRdHero>
</template>

<script setup lang="ts">
/**
 * Hero of the products page: the redesigned storefront hero with the headline, the two calls to action and the trust
 * chips.
 *
 * "View Products" scrolls to the catalogue section of the same page (`products-section`); "Compare hosting plans" goes to the hosting page. Everything it shows is a locale key.
 */

import { UiButtonVariant, UiGap, UiSize } from '~/utils/ui/enums'
import { ArrowDown, Headphones, Lock, Server, Zap } from 'lucide-vue-next'
import { SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import CatalogRdHero from '~/components/catalog/RdHero.vue'
import type { TrustItem } from '~/components/catalog/RdHero.vue'

/** Translator for the trust chips. */
const { t } = useI18n()

/** The products page's own trust chips: support, encryption and uptime. */
const trustBadges = computed<TrustItem[]>(() => [
  { label: t('products.hero.trustBadges.support'), icon: Headphones },
  { label: t('products.hero.trustBadges.encryption'), icon: Lock },
  { label: t('products.hero.trustBadges.uptime'), icon: Zap },
])

/** Id of the catalogue section the first call to action scrolls to. */
const CATALOG_SECTION_ID = 'products-section'

/** Prefixes a path with the active language. */
const localePath = useLocalePath()

/** Scrolls the catalogue section into view. */
const scrollToProducts = (): void => {
  document.getElementById(CATALOG_SECTION_ID)?.scrollIntoView({ behavior: 'smooth' })
}
</script>
