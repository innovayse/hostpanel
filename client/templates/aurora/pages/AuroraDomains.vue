<template>
  <UiStack gap="none" class="relative overflow-hidden font-aurora text-tx">
    <UiBackdrop variant="aurora" />

    <UiContainer class="relative">
      <UiStack :as="UiStackTag.Section" align="center" gap="none" class="relative pb-6 pt-10 sm:pb-9 sm:pt-[clamp(48px,7vw,80px)] text-center">
        <UiText tone="inherit" size="inherit" :class="[EYEBROW_CLASS, 'text-ac1']">{{ t('aurora.domainsPage.eyebrow') }}</UiText>
        <UiHeading :level="1" size="bare" :class="[PAGE_TITLE_CLASS, 'mt-3.5']" data-testid="domains-title">
          {{ t('aurora.domainsPage.title') }}
        </UiHeading>
        <UiText size="inherit" tone="inherit" class="mx-auto mt-3 max-w-[75ch] text-base sm:mt-4 sm:text-[17px] leading-relaxed text-mut">
          {{ t('aurora.domainsPage.lead') }}
        </UiText>

        <UiStack gap="none" class="mt-6 w-full sm:mt-[30px]">
          <AuroraDomainSearchBar
            :categories="categories"
            :active="activeCategory"
            :has-zones="priceRows.length > 0"
            :initial-query="query"
            @search="term => emit('search', term)"
            @update:category="value => emit('update:category', value)"
          />
        </UiStack>
      </UiStack>

      <UiAlert v-if="error" :variant="UiAlertVariant.Error" class="mb-4 text-left" data-testid="domains-error">
        {{ error }}
      </UiAlert>

      <AuroraDomainResults
        :results="results"
        :pending="pending"
        :has-zones="priceRows.length > 0"
        :in-cart="inCart"
        @add="domain => emit('add', domain)"
      />

      <AuroraTldTable :rows="priceRows" :active="activeCategory" />
    </UiContainer>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * aurora domains page.
 * Presentation only: pricing, lookup results and cart state arrive from
 * pages/domains/index.vue, and adding to the cart is emitted back to it.
 */
import AuroraDomainSearchBar from '~/templates/aurora/sections/DomainSearchBar.vue'
import AuroraDomainResults from '~/templates/aurora/sections/DomainResults.vue'
import AuroraTldTable from '~/templates/aurora/sections/TldTable.vue'
import { EYEBROW_CLASS, PAGE_TITLE_CLASS } from '~/templates/aurora/typography'
import { ALL_CATEGORY } from '~/templates/aurora/types/allcategory'
import type { DomainResult } from '~/types/domainresult'
import type { TldPriceRow } from '~/types/tldpricerow'
import { UiAlertVariant, UiStackTag } from '~/utils/ui/enums'

withDefaults(defineProps<{
  /** Priced extensions, for the price table and the "has zones" decision. */
  priceRows?: TldPriceRow[]
  /** Lookup results. */
  results?: DomainResult[]
  /** Whether a lookup is under way. */
  pending?: boolean
  /** Category names for the filter, including the "all" sentinel. */
  categories?: string[]
  /** The selected category. */
  activeCategory?: string
  /** Domains already in the cart. */
  inCart?: string[]
  /** The name the last search ran for; the search field shows it. */
  query?: string
  /** The sentence for a refused search or add to the cart; empty when there is none to show. */
  error?: string
}>(), {
  priceRows: () => [],
  results: () => [],
  pending: false,
  categories: () => [],
  activeCategory: ALL_CATEGORY,
  inCart: () => [],
  query: '',
  error: '',
})

/** Events this component raises. */
const emit = defineEmits<{
  /** The visitor submitted a domain search term. */
  search: [term: string]
  /** The visitor picked a category. */
  'update:category': [category: string]
  /** The visitor added an available domain to the cart. */
  add: [domain: string]
}>()

/** Translator for the active locale. */
const { t } = useI18n()
</script>
