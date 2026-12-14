<template>
  <UiBlock as="section" class="rd-page relative px-4 pt-8 sm:px-6 lg:px-8" :data-testid="testid">
    <UiContainer>
      <UiBlock as="section" class="rd-hero p-4 sm:px-10 sm:py-14">
        <UiBlock as="span" class="rd-grid-bg" aria-hidden="true" />
        <UiDecor class="rd-float -left-10 bottom-0 h-40 w-40 rounded-full bg-rd-accent-soft blur-3xl [.tpl-classic_&]:hidden" />
        <UiReveal class="flex flex-col gap-4 lg:w-3/4">
          <UiBlock as="span" class="inline-flex w-fit items-center gap-2 rd-eyebrow">
            <UiBlock as="span" class="rd-live-dot text-rd-accent" aria-hidden="true" />
            {{ eyebrow }}
          </UiBlock>
          <UiText
            :as="UiTextTag.H1"
            size="inherit"
            tone="inherit"
            weight="bold"
            class="break-words font-display text-xl leading-[1.1] tracking-tight text-rd-text sm:text-5xl"
            :data-testid="`${testid}-title`"
          >
            {{ title }}
            <UiBlock as="span" class="rd-grad-text">{{ accent }}</UiBlock>
          </UiText>
          <UiText v-if="subtitle" size="inherit" tone="inherit" class="max-w-[75ch] text-sm text-rd-muted sm:text-lg">
            {{ subtitle }}
          </UiText>
        </UiReveal>
        <UiReveal v-if="$slots.default" :step="2" class="mt-4 sm:mt-8">
          <slot />
        </UiReveal>
        <UiReveal v-if="trust" :step="3" class="mt-4 flex flex-wrap gap-1.5 sm:mt-8 sm:gap-2" data-testid="rd-trust">
          <UiBlock v-for="item in shownTrust" :key="item.label" as="span" class="rd-chip max-sm:min-h-8 max-sm:gap-1.5 max-sm:px-2.5 max-sm:py-1 max-sm:text-xs">
            <component :is="item.icon" :size="15" :stroke-width="2" class="text-rd-accent" />
            {{ item.label }}
          </UiBlock>
        </UiReveal>
      </UiBlock>
    </UiContainer>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * CatalogRdHero: the redesigned storefront hero shared by the catalogue and purchase pages: an eyebrow with a live dot,
 * a headline whose last words carry the brand gradient, a lead line, an optional slot (a search, a cycle switch) and a
 * row of trust chips, over the drifting brand glow and the faded grid of `.rd-hero`. Everything rises in on draw.
 */
import { Clock, Headphones, ShieldCheck, Zap } from 'lucide-vue-next'
import type { Component } from 'vue'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of CatalogRdHero. */
interface Props {
  /** Small caption above the headline. */
  eyebrow: string
  /** The plain part of the headline. */
  title: string
  /** The last words of the headline, painted with the brand gradient. */
  accent?: string
  /** The lead line under the headline. */
  subtitle?: string
  /** Whether to show the trust chips. */
  trust?: boolean
  /** `data-testid` of the hero. */
  testid?: string
  /** The page's own trust chips; the shared four (`rdCatalog.trust.*`) when unset. */
  trustBadges?: readonly TrustItem[]
}

/** One trust chip: its label, already translated, and its icon. */
export interface TrustItem {
  /** The chip's label. */
  label: string
  /** The chip's icon. */
  icon: Component
}

/** Props of the hero with their defaults applied. */
const props = withDefaults(defineProps<Props>(), { accent: '', subtitle: '', trust: true, testid: 'rd-hero', trustBadges: undefined })

/** Translator for the shared trust chips. */
const { t } = useI18n()

/** The shared trust chips in display order. */
const defaultTrust = computed<TrustItem[]>(() => [
  { label: t('rdCatalog.trust.uptime'), icon: Zap },
  { label: t('rdCatalog.trust.support'), icon: Headphones },
  { label: t('rdCatalog.trust.secure'), icon: ShieldCheck },
  { label: t('rdCatalog.trust.moneyBack'), icon: Clock },
])

/** The chips drawn: the page's own when it gave some, otherwise the shared ones. */
const shownTrust = computed(() => props.trustBadges ?? defaultTrust.value)
</script>
