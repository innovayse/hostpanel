<template>
  <UiAccent :color="color">
    <!-- Features -->
    <UiStack v-if="features.length > 0" :as="UiStackTag.Section" gap="none" :class="[brandFallback, ACCENT_CLASSIC_SCOPE_CLASS, 'rd-page py-10 sm:py-16']" data-testid="trial-features">
      <UiContainer class="w-full">
        <UiHeading :level="2" size="bare" class="mb-6 break-words text-center font-display text-lg font-bold tracking-tight text-rd-text sm:mb-10 sm:text-3xl">{{ $t('trial.featuresTitle', { product: name }) }}</UiHeading>
        <UiGrid cols="1" gap="md" class="md:grid-cols-2">
          <UiCard
            v-for="(feature, index) in features"
            :key="index"
            tone="bare"
            padding="sm"
            class="rd-card rd-lift flex items-center gap-3 animate-reveal-up motion-reduce:animate-none hover:border-accent-item-edge-medium"
            :class="revealDelay(index * 60)"
          >
            <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="none" :class="[accent.tintStrong, 'h-8 w-8 shrink-0 rounded-full']">
              <CheckCircle :size="16" :stroke-width="2" :class="accent.text" />
            </UiStack>
            <UiText :as="UiTextTag.Span" size="sm" tone="inherit" class="text-rd-text">{{ feature }}</UiText>
          </UiCard>
        </UiGrid>
      </UiContainer>
    </UiStack>

    <!-- Perks -->
    <UiStack :as="UiStackTag.Section" gap="none" :class="[brandFallback, ACCENT_CLASSIC_SCOPE_CLASS, 'rd-page pb-12 pt-4 sm:pb-20']" data-testid="trial-perks">
      <UiContainer class="w-full">
        <UiGrid cols="1" gap="md" class="sm:gap-6 md:grid-cols-3">
          <UiCard
            v-for="(perk, index) in perks"
            :key="perk.key"
            tone="bare"
            padding="lg"
            class="rd-card rd-lift group text-center animate-reveal-up motion-reduce:animate-none"
            :data-testid="`trial-perk-${perk.key}`"
            :class="revealDelay(index * 100)"
          >
            <UiStack direction="row" align="center" justify="center" gap="none" :class="[accent.tintStrong, 'mx-auto mb-4 h-10 w-10 rounded-2xl sm:h-14 sm:w-14 transition-transform group-hover:-rotate-6 group-hover:scale-110 motion-reduce:transition-none']">
              <component :is="perk.icon" :size="20" :stroke-width="2" :class="accent.text" />
            </UiStack>
            <UiText weight="semibold" tone="inherit" class="mb-1 text-rd-text">{{ $t(`trial.perks.${perk.key}.title`) }}</UiText>
            <UiText size="sm" tone="inherit" class="text-rd-muted">{{ $t(`trial.perks.${perk.key}.desc`) }}</UiText>
          </UiCard>
        </UiGrid>

        <UiStack gap="none" align="center" class="rd-promo mt-8 p-4 py-8 text-center sm:mt-12 sm:px-6 sm:py-12">
          <UiHeading :level="2" size="bare" class="mb-6 break-words font-display text-lg font-bold tracking-tight text-on-brand sm:text-2xl md:text-3xl">{{ $t('trial.title', { product: name }) }}</UiHeading>
          <UiAccentButton appearance="solid" :href="trialUrl" size="lg" class="group shadow-accent-lift transition-transform hover:-translate-y-0.5" data-testid="trial-cta-bottom">
            <Rocket :size="18" :stroke-width="2" class="transition-transform group-hover:-translate-y-0.5 group-hover:translate-x-0.5" />
            {{ $t('trial.cta') }}
          </UiAccentButton>
          <UiText size="sm" tone="inherit" class="mt-3 text-on-brand/75">{{ $t('trial.noCc') }}</UiText>
        </UiStack>
      </UiContainer>
    </UiStack>
  </UiAccent>
</template>

<script setup lang="ts">
/**
 * Body of the trial page: the product's feature lines, the three trial perks and the closing
 * trial call to action, painted in the product's own accent colour.
 */

import { revealDelay } from '~/utils/reveal'
import { CheckCircle, Clock, CreditCard, Headphones, Rocket } from 'lucide-vue-next'
import { TrialPerk } from '~/types/trialperk'
import { ACCENT_BRAND_CLASS, ACCENT_CLASSES, ACCENT_CLASSIC_SCOPE_CLASS, isAccentColor } from '~/utils/ui/accent'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Props of TrialDetails. */
interface Props {
  /** Display name of the product. */
  name: string
  /** Accent colour of the product, as a hex string. */
  color: string
  /** Where the trial call to action leads. */
  trialUrl: string
  /** Feature lines of the product; the section is hidden when there are none. */
  features: string[]
}

/** The component props. */
const props = defineProps<Props>()

/** Accent classes the body reads (the colour itself is set by the surrounding UiAccent). */
const accent = ACCENT_CLASSES

/** Points the accent at the portal brand colour when the product has no valid colour of its own. */
const brandFallback = computed(() => (isAccentColor(props.color) ? '' : ACCENT_BRAND_CLASS))

/** The perks in display order, each with the icon that stands for it. */
const perks = [
  { key: TrialPerk.NoCc, icon: CreditCard },
  { key: TrialPerk.Duration, icon: Clock },
  { key: TrialPerk.Support, icon: Headphones },
]
</script>
