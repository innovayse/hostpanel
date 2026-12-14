<template>
  <UiStack v-if="items.length" :as="UiStackTag.Section" gap="none" class="relative py-10 sm:py-16 md:py-20" data-testid="products-testimonials">
    <UiContainer class="w-full">
      <MarketingSectionHeader class="mb-8 sm:mb-12" :subtitle="$t('products.testimonials.subtitle')">
        <template #title>
          <i18n-t keypath="products.testimonials.title" tag="span">
            <template #thousands>
              <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" weight="bold" class="rd-grad-text">{{ $t('products.testimonials.thousandsHighlight') }}</UiText>
            </template>
          </i18n-t>
        </template>
      </MarketingSectionHeader>

      <UiGrid cols="1" gap="md" class="sm:gap-6 md:grid-cols-3">
        <UiCard
          v-for="(testimonial, index) in items"
          :key="testimonial.id"
          tone="bare"
          class="rd-card rd-lift p-4 sm:p-6 animate-reveal-up motion-reduce:animate-none"
          :data-testid="`product-testimonial-${testimonial.id}`"
          :class="revealDelay(index * 100)"
        >
          <UiStack direction="row" gap="none" class="gap-1 mb-4">
            <Star v-for="star in testimonial.rating" :key="star" :size="14" :stroke-width="2" fill="currentColor" class="text-rd-warn" />
          </UiStack>

          <UiText size="sm" tone="inherit" class="mb-5 leading-relaxed text-rd-text">"{{ testimonial.text }}"</UiText>

          <UiStack direction="row" align="center" gap="sm" class="border-t border-rd-line pt-4">
            <UiAvatar :first-name="testimonial.name" />
            <UiStack gap="none">
              <UiText size="sm" weight="semibold">{{ testimonial.name }}</UiText>
              <UiText v-if="testimonial.company" size="xs" tone="inherit" class="text-rd-muted">{{ testimonial.company }}</UiText>
            </UiStack>
          </UiStack>
        </UiCard>
      </UiGrid>
    </UiContainer>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Three client testimonials for the products page, each quote cut to 120 characters. They come
 * from the storefront store; with none the section renders nothing.
 */

import { revealDelay } from '~/utils/reveal'
import { Star } from 'lucide-vue-next'
import { useStorefrontStore } from '~/stores/storefront'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Longest quote shown before it is cut with an ellipsis. */
const QUOTE_LIMIT = 120

/** The active language; the quotes are re-read when it changes. */
const { locale } = useI18n()

/** The storefront content: testimonials, partners, projects and FAQs. */
const storefront = useStorefrontStore()

// Not awaited: Nuxt still holds the server render for it, and the section stays synchronous.
useAsyncData('storefront:testimonials', () => storefront.loadTestimonials(), { watch: [locale] })

/** The first three testimonials with their shortened text. */
const items = computed(() => storefront.testimonials.slice(0, 3).map((testimonial) => ({
  id: testimonial.id,
  name: testimonial.name,
  company: testimonial.company,
  rating: testimonial.rating,
  text: testimonial.quote.length > QUOTE_LIMIT ? `${testimonial.quote.slice(0, QUOTE_LIMIT)}...` : testimonial.quote,
})))
</script>
