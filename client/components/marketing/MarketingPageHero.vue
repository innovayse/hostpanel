<template>
  <UiSection
    :contained="false"
    padding="none"
    class="relative isolate overflow-hidden border-b border-rd-line"
    data-testid="ui-page-hero"
  >
    <MarketingGlow />
    <UiContainer class="relative py-10 sm:py-14 md:py-20">
      <UiStack gap="none" class="max-w-[75ch]">
        <slot name="breadcrumbs" />
        <UiText
          v-if="badge"
          :as="UiTextTag.Span"
          tone="inherit"
          size="inherit"
          class="rd-chip rd-rise mb-5 self-start text-rd-accent"
          data-testid="ui-page-hero-badge"
        >
          <UiBlock as="span" class="rd-live-dot" aria-hidden="true" />
          {{ badge }}
        </UiText>
        <UiHeading
          :level="UiHeadingLevel.H1"
          size="bare"
          class="rd-rise break-words font-display text-2xl font-bold leading-[1.08] tracking-tight text-rd-text [animation-delay:60ms] sm:text-4xl md:text-5xl lg:text-6xl"
          data-testid="ui-page-hero-title"
        >
          {{ title }}
          <UiBlock v-if="highlight" as="span" class="rd-grad-text">{{ highlight }}</UiBlock>
        </UiHeading>
        <UiText
          v-if="subtitle"
          size="lg"
          tone="inherit"
          class="rd-rise mt-3 max-w-[75ch] text-rd-muted sm:mt-5 [animation-delay:120ms]"
          data-testid="ui-page-hero-subtitle"
        >
          {{ subtitle }}
        </UiText>
      </UiStack>
      <slot />
    </UiContainer>
  </UiSection>
</template>

<script setup lang="ts">
/**
 * MarketingPageHero: the opening band of a redesigned public page (about, contact, status). Two drifting brand glows
 * and the faded grid behind a badge with a breathing dot, the h1 (with an optional word in the brand gradient) and one
 * lead sentence, each rising into place one after another. The default slot sits under them, full width (the status
 * page puts its live state card there); `breadcrumbs` goes above the badge.
 */
import MarketingGlow from '~/components/marketing/MarketingGlow.vue'
import { UiHeadingLevel, UiTextTag } from '~/utils/ui/enums'

/** Props of MarketingPageHero. */
interface Props {
  /** Small pill above the title. */
  badge?: string
  /** The page title, rendered as the h1. */
  title: string
  /** Word or phrase painted with the brand gradient after the title. */
  highlight?: string
  /** One lead sentence under the title. */
  subtitle?: string
}

withDefaults(defineProps<Props>(), {
  badge: undefined,
  highlight: undefined,
  subtitle: undefined,
})
</script>
