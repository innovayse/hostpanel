<template>
  <UiSection padding="sm" :data-testid="testid">
    <UiCard tone="bare" padding="none" :class="frameClasses">
      <!-- Decoration: the faded grid, a slow glow in the far corner and the brand hairline on top. -->
      <UiDecor class="rd-grid-bg" />
      <UiDecor class="-bottom-32 -left-24 -z-10 h-72 w-72 rounded-full bg-rd-accent/15 blur-3xl rd-float" />
      <UiDecor class="inset-x-0 top-0 h-px bg-gradient-brand opacity-70" />

      <UiStack align="center" :gap="compact ? 'sm' : 'md'" class="relative mx-auto w-full max-w-[75ch] text-center">
        <slot name="breadcrumbs" />

        <UiReveal v-if="$slots.mark">
          <slot name="mark" />
        </UiReveal>

        <UiReveal v-if="eyebrow">
          <UiBlock as="span" class="inline-flex items-center gap-2 rounded-full border border-rd-line bg-rd-surface/80 px-3 py-1 text-xs font-semibold uppercase tracking-wider text-rd-accent backdrop-blur" data-testid="ui-page-hero-badge">
            <component :is="icon" v-if="icon" :size="14" :stroke-width="2" />
            <UiLiveDot v-else :tone="UiTone.Primary" />
            {{ eyebrow }}
          </UiBlock>
        </UiReveal>

        <UiReveal :step="1" class="w-full">
          <UiHeading :level="1" size="bare" :class="titleClasses" :data-testid="headingTestid">
            {{ title }}
            <UiBlock as="span" v-if="highlight" class="rd-grad-text">{{ highlight }}</UiBlock>
          </UiHeading>
        </UiReveal>

        <UiReveal v-if="subtitle" :step="2">
          <UiText size="lg" tone="muted" class="mx-auto max-w-[75ch]" data-testid="ui-page-hero-subtitle">
            {{ subtitle }}
          </UiText>
        </UiReveal>

        <UiReveal v-if="$slots.default" :step="3" class="mt-2 w-full">
          <slot />
        </UiReveal>

        <UiReveal v-if="$slots.footer" :step="4" class="w-full">
          <UiStack direction="row" wrap justify="center" gap="xs">
            <slot name="footer" />
          </UiStack>
        </UiReveal>
      </UiStack>
    </UiCard>
  </UiSection>
</template>

<script setup lang="ts">
/**
 * KbSupportHero: the opening band of the public support pages (knowledgebase, FAQ, announcements).
 *
 * A framed hero surface with the drifting brand glow and faded grid of the redesign (`rd-hero`), a small eyebrow pill,
 * a large title with an optional gradient-painted phrase, a lead sentence, then the default slot (the big search field)
 * and a `footer` slot for chips (counts, topic links). `breadcrumbs` sits on top and `mark` above the eyebrow (a topic
 * tile). Every block rises in after the one before it; reduced motion lands them at once. With `highlight` alone the
 * whole title is painted with the gradient. The badge, the h1 and the lead sentence keep the `ui-page-hero-*` test ids of
 * the page hero these pages used before.
 */
import type { Component } from 'vue'
import { UiTone } from '~/utils/ui/enums'

/** Props of KbSupportHero. */
interface Props {
  /** Short uppercase caption above the title. */
  eyebrow?: string
  /** The page title, the h1; may be left out when `highlight` carries the whole title. */
  title?: string
  /** Phrase painted with the brand gradient after the title. */
  highlight?: string
  /** One lead sentence under the title. */
  subtitle?: string
  /** Lucide icon in the eyebrow pill; a breathing dot when omitted. */
  icon?: Component
  /** A shorter band, for a topic page under the landing page. */
  compact?: boolean
  /** `data-testid` of the band. */
  testid?: string
  /** `data-testid` of the h1. */
  headingTestid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  eyebrow: undefined,
  title: '',
  highlight: undefined,
  subtitle: undefined,
  icon: undefined,
  compact: false,
  testid: 'support-hero',
  headingTestid: 'ui-page-hero-title',
})

/** Class list of the hero frame: the redesign hero surface, its radius and the vertical room per size. */
const frameClasses = computed(() => [
  'rd-hero !rounded-[28px] px-5 sm:px-10',
  props.compact ? 'py-8 sm:py-10' : 'py-12 sm:py-16',
].join(' '))

/** Class list of the h1: display size on the landing pages, one step smaller on a topic page. */
const titleClasses = computed(() => [
  'min-w-0 break-words font-bold tracking-tight text-rd-text',
  props.compact ? 'text-xl break-words sm:text-4xl' : 'text-xl break-words sm:text-5xl md:text-6xl',
].join(' '))
</script>
