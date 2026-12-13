<template>
  <UiStack
    direction="row"
    wrap
    justify="center"
    gap="xs"
    data-testid="faq-category-nav"
  >
    <UiButton
      v-if="showAll"
      :to="localePath(SITE_FAQ_PATH)"
      variant="bare"
      size="sm"
      pill
      :class="['rd-chip', CLASSIC_CHIP]"
      data-testid="faq-category-all"
    >
      <LayoutGrid :size="14" :stroke-width="2" class="mr-1.5" />
      {{ t('faq.categories.all') }}
    </UiButton>
    <UiButton
      v-for="category in categories"
      :key="category.value"
      :to="localePath(siteFaqCategoryPath(category.slug))"
      variant="bare"
      size="sm"
      pill
      :class="category.value === active ? ['rd-btn-brand', CLASSIC_CHIP_ACTIVE] : ['rd-chip', CLASSIC_CHIP]"
      :aria-current="category.value === active ? 'page' : undefined"
      :data-testid="`faq-category-${category.slug}`"
    >
      <component :is="category.icon" :size="14" :stroke-width="2" class="mr-1.5" />
      {{ category.label }}
      <UiTile v-if="counts" size="sm" rounded class="ml-2 bg-rd-text/5 text-current dark:bg-rd-text/10">
        {{ counts[category.value] ?? 0 }}
      </UiTile>
    </UiButton>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * FaqCategoryNav: the row of links to the FAQ topic pages.
 *
 * Real links rather than client-side tabs, so every topic page is reachable (and crawlable) from
 * the FAQ landing page. Each link is a pill chip with the topic's icon and, when `counts` is given, how many questions
 * it holds; the current topic is the brand-gradient chip and an "All" link leads back to the landing page. Under the
 * classic template the links are flat bordered chips and the current topic a solid brand chip.
 */
import type { Component } from 'vue'
import { LayoutGrid, Package, Sparkles } from 'lucide-vue-next'
import { FaqCategory } from '~/types/faqcategory'
import { faqCategorySlug } from '~/utils/faqCategory'
import { SITE_FAQ_PATH, siteFaqCategoryPath } from '~/constants/siteRoutes'

/** Props of FaqCategoryNav. */
interface Props {
  /** The topic whose page is open; it is drawn as the selected link. */
  active?: FaqCategory
  /** Adds the leading "All" link to the landing page. */
  showAll?: boolean
  /** Questions per topic, shown in each chip; no counts when omitted. */
  counts?: Partial<Record<FaqCategory, number>>
}

withDefaults(defineProps<Props>(), {
  active: undefined,
  showAll: false,
  counts: undefined,
})

/** Classic-only look of a topic link: white chip, hairline border, charcoal text, brand on hover. */
const CLASSIC_CHIP = '[.tpl-classic_&]:rounded-md [.tpl-classic_&]:border [.tpl-classic_&]:border-classic-border-strong [.tpl-classic_&]:bg-classic-surface [.tpl-classic_&]:text-classic-ink [.tpl-classic_&]:hover:border-classic-brand [.tpl-classic_&]:hover:bg-classic-brand-soft'

/** Classic-only look of the current topic: solid brand fill. */
const CLASSIC_CHIP_ACTIVE = '[.tpl-classic_&]:rounded-md [.tpl-classic_&]:border [.tpl-classic_&]:border-classic-fill [.tpl-classic_&]:bg-classic-fill [.tpl-classic_&]:text-classic-on-brand [.tpl-classic_&]:hover:bg-classic-fill-hover'

/** The icon of each topic. */
const TOPIC_ICONS: Record<FaqCategory, Component> = {
  [FaqCategory.General]: Sparkles,
  [FaqCategory.Products]: Package,
}

/** Translates a key in the active language. */
const { t } = useI18n()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()

/** Every topic with its URL slug, its icon and its label in the active language. */
const categories = computed(() => Object.values(FaqCategory).map(value => ({
  value,
  slug: faqCategorySlug(value),
  icon: TOPIC_ICONS[value],
  label: t(`faq.categories.${faqCategorySlug(value)}`)
})))
</script>
