<template>
  <UiAccent :color="color">
    <UiStack :as="UiStackTag.Section" gap="none" :class="[brandFallback, ACCENT_CLASSIC_SCOPE_CLASS, 'rd-page relative overflow-hidden px-4 pt-8 sm:px-6 lg:px-8']" data-testid="trial-hero">
      <UiContainer class="relative z-10 w-full">
        <UiBlock as="section" class="rd-hero p-4 text-center sm:px-10 sm:py-14 md:py-20">
          <UiBlock as="span" class="rd-grid-bg" aria-hidden="true" />
          <UiDecor :class="[accent.tintStrong, 'rd-float left-1/2 top-10 h-64 w-64 -translate-x-1/2 rounded-full blur-3xl']" />

          <UiReveal class="relative flex flex-col items-center">
            <UiStack gap="none" class="relative mb-4 sm:mb-6">
              <UiDecor :class="[accent.tintStrong, 'inset-0 scale-150 rounded-3xl blur-2xl']" />
              <UiAccentTile :icon="icon" size="xl" class="rd-float relative shadow-accent-lift" />
            </UiStack>

            <UiStack :as="UiStackTag.Span" direction="row" align="center" gap="xs" class="rd-chip mb-4 text-rd-text sm:mb-6">
              <UiBlock as="span" :class="[accent.text, 'rd-live-dot']" aria-hidden="true" />
              <Zap :size="14" :stroke-width="2" :class="accent.text" />
              {{ $t('trial.badge') }}
            </UiStack>

            <UiHeading
              :level="1"
              size="bare"
              class="mb-4 break-words font-display text-xl font-bold leading-[1.1] tracking-tight text-rd-text sm:text-3xl md:text-6xl"
              data-testid="trial-title"
            >
              {{ $t('trial.title', { product: name }) }}
            </UiHeading>
            <UiText tone="inherit" size="lg" class="mx-auto mb-6 max-w-[75ch] text-rd-muted max-sm:text-sm sm:mb-10">{{ $t('trial.subtitle') }}</UiText>
          </UiReveal>

          <UiReveal :step="2" class="relative flex flex-col items-center justify-center gap-3 sm:flex-row">
            <UiAccentButton appearance="solid" :href="trialUrl" size="lg" class="group shadow-accent-lift transition-transform hover:-translate-y-0.5" data-testid="trial-cta">
              <Rocket :size="18" :stroke-width="2" class="transition-transform group-hover:-translate-y-0.5 group-hover:translate-x-0.5" />
              {{ $t('trial.cta') }}
            </UiAccentButton>

            <UiAccentButton appearance="outline" size="lg" :to="localePath(learnMoreUrl)" data-testid="trial-learn-more">
              {{ $t('common.learnMore') }}
            </UiAccentButton>
          </UiReveal>

          <UiReveal :step="3" class="relative mt-4 flex flex-wrap items-center justify-center gap-2 sm:mt-6">
            <UiStack :as="UiStackTag.Span" direction="row" align="center" gap="xs" class="rd-chip">
              <ShieldCheck :size="15" :stroke-width="2" class="text-rd-ok" />
              {{ $t('trial.noCc') }}
            </UiStack>
          </UiReveal>
        </UiBlock>
      </UiContainer>
    </UiStack>
  </UiAccent>
</template>

<script setup lang="ts">
/**
 * Hero of the trial page in the redesigned storefront look: a lifted hero panel with the faded grid and a glow in the
 * product's own accent colour, the product's floating mark, a live "trial" chip, the title, the trial and learn-more
 * calls to action and the "no credit card" chip. Everything rises in on draw.
 */
import { Rocket, ShieldCheck, Zap } from 'lucide-vue-next'
import { ACCENT_BRAND_CLASS, ACCENT_CLASSES, ACCENT_CLASSIC_SCOPE_CLASS, isAccentColor } from '~/utils/ui/accent'
import { UiStackTag } from '~/utils/ui/enums'

/** Props of TrialHero. */
interface Props {
  /** Display name of the product. */
  name: string
  /** Full icon name of the product, e.g. `mdi:server`. */
  icon: string
  /** Accent colour of the product, as a hex string. */
  color: string
  /** Where the trial call to action leads. */
  trialUrl: string
  /** The product's catalogue page (the learn-more link, before localisation). */
  learnMoreUrl: string
}

/** The component props. */
const props = defineProps<Props>()

/** Prefixes a path with the active language. */
const localePath = useLocalePath()

/** Accent classes the hero reads (the colour itself is set by the surrounding UiAccent). */
const accent = ACCENT_CLASSES

/** Points the accent at the portal brand colour when the product has no valid colour of its own. */
const brandFallback = computed(() => (isAccentColor(props.color) ? '' : ACCENT_BRAND_CLASS))
</script>
