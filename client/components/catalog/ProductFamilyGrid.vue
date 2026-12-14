<template>
  <UiStack id="products-section" :as="UiStackTag.Section" gap="none" class="relative py-10 sm:py-16 md:py-20" data-testid="products-catalog">
    <UiContainer class="w-full">
      <!-- Product navigation -->
      <UiStack gap="xs" class="mb-8 md:mb-10">
        <UiText :as="UiTextTag.Span" tone="inherit" class="rd-eyebrow">{{ $t('common.products') }}</UiText>
        <UiHeading :level="2" size="bare" class="break-words font-display text-lg font-bold tracking-tight text-rd-text sm:text-2xl md:text-3xl">{{ $t('products.hero.cta.viewProducts') }}</UiHeading>
      </UiStack>
      <UiStack direction="row" wrap gap="xs" class="mb-6 sm:mb-10 sm:gap-2">
        <UiButton
          v-for="(product, index) in products"
          :key="product.id"
          variant="bare"
          size="sm"
          :icon="product.icon"
          :to="hrefFor(product)"
          class="rd-chip whitespace-nowrap animate-reveal-up motion-reduce:animate-none"
          :data-testid="`product-nav-${product.id}`"
          :class="revealDelay(index * 100)"
        >
          {{ product.name }}
        </UiButton>
      </UiStack>

      <!-- Catalogue grid -->
      <UiBalancedGrid :count="products.length" data-testid="product-grid">
        <CatalogProductFamilyCard v-for="(product, index) in products" :key="product.id" :product="product" :index="index" />
      </UiBalancedGrid>
    </UiContainer>

  </UiStack>
</template>

<script setup lang="ts">
/**
 * The catalogue of the products page: a row of family shortcuts and one card per family.
 *
 * Each card is a `ProductFamilyCard`, coloured by its family's own accent. A family that has a
 * `learnMoreUrl` links there; one without links to its detail page.
 */

import { revealDelay } from '~/utils/reveal'
import type { ProductFamily } from '~/types/productfamily'
import { siteProductFamilyPath } from '~/constants/siteRoutes'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Props of ProductFamilyGrid. */
interface Props {
  /** The families to show, in order. */
  products: ProductFamily[]
}

defineProps<Props>()

/** Prefixes a path with the active language. */
const localePath = useLocalePath()

/**
 * The localized address a family's shortcut links to.
 *
 * @param product The family.
 * @returns Its learn-more page, or its detail page when it has none.
 */
const hrefFor = (product: ProductFamily): string => localePath(product.learnMoreUrl || siteProductFamilyPath(product.id))
</script>
