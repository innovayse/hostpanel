<template>
  <UiStack :as="UiStackTag.Section" gap="none" class="rd-page relative overflow-hidden py-10 sm:py-16 md:py-20" data-testid="products-benefits">
    <UiDecor class="rd-float left-1/2 top-1/3 h-80 w-80 -translate-x-1/2 rounded-full bg-rd-accent-soft blur-3xl" />

    <UiContainer class="relative z-10 w-full">
      <MarketingSectionHeader class="mb-8 sm:mb-16" :subtitle="$t('products.benefits.subtitle')">
        <template #title>
          <i18n-t keypath="products.benefits.title" tag="span">
            <template #benefitsHighlight>
              <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" weight="bold" class="rd-grad-text">{{ $t('products.benefits.benefitsHighlight') }}</UiText>
            </template>
          </i18n-t>
        </template>
      </MarketingSectionHeader>

      <!-- Benefits -->
      <UiGrid cols="1" gap="md" class="mb-8 sm:mb-10 sm:grid-cols-2 sm:gap-6 lg:grid-cols-4">
        <UiCard
          v-for="(benefit, index) in benefits"
          :key="benefit.key"
          :class="revealDelay(index * 100)"
          tone="bare"
          padding="lg"
          class="rd-card rd-lift rd-spot group relative h-full overflow-hidden text-left animate-reveal-up motion-reduce:animate-none hover:border-rd-accent-edge"
          :data-testid="`benefit-${benefit.key}`"
        >
          <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="none" class="rd-btn-brand relative mb-4 h-10 w-10 rounded-xl sm:mb-5 sm:h-12 sm:w-12 transition-transform duration-300 group-hover:-rotate-6 group-hover:scale-110 motion-reduce:transition-none">
            <Icon :name="benefit.icon" class="text-xl sm:text-2xl" />
          </UiStack>

          <UiHeading :level="3" size="bare" class="relative mb-2 break-words font-display text-base font-bold sm:text-lg text-rd-text">{{ benefit.title }}</UiHeading>
          <UiText size="sm" tone="inherit" class="relative leading-relaxed text-rd-muted">{{ benefit.description }}</UiText>

          <UiDecor class="bottom-0 left-0 h-0.5 w-0 bg-[image:var(--rd-grad)] transition-all duration-500 group-hover:w-full" />
        </UiCard>
      </UiGrid>

      <!-- Reassurances -->
      <UiGrid cols="1" gap="md" class="sm:gap-6 md:grid-cols-3">
        <UiCard
          v-for="(item, index) in reassurances"
          :key="item.key"
          tone="bare"
          padding="md"
          :class="[item.hoverBorder, 'rd-card rd-lift group flex items-center gap-4 text-left animate-reveal-up motion-reduce:animate-none', revealDelay((index + 1) * 100)]"
          :data-testid="`reassurance-${item.key}`"
        >
          <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="none" :class="[item.iconBg, 'h-11 w-11 shrink-0 rounded-full transition-transform group-hover:scale-110 motion-reduce:transition-none']">
            <component :is="item.icon" :size="22" :stroke-width="2" :class="item.iconColor" />
          </UiStack>
          <UiStack gap="none">
            <UiText size="sm" weight="semibold" tone="inherit" class="text-rd-text">{{ $t(`products.benefits.additional.${item.key}.title`) }}</UiText>
            <UiText size="xs" tone="inherit" class="text-rd-muted">{{ $t(`products.benefits.additional.${item.key}.description`) }}</UiText>
          </UiStack>
        </UiCard>
      </UiGrid>
    </UiContainer>

  </UiStack>
</template>

<script setup lang="ts">
/**
 * The benefits block of the products page: four reasons to host with us (speed, security, human
 * support, an easy start) and three reassurances (trial, refund policy, clear pricing).
 *
 * The cards enter with a CSS keyframe (`animate-reveal-up`) rather than a scroll-triggered
 * directive: the markup is never rendered hidden, so the content shows in server HTML, before
 * hydration, in both themes and when nothing ever scrolls it into view.
 */

import { revealDelay } from '~/utils/reveal'
import { BadgeCheck, CheckCircle, ShieldCheck } from 'lucide-vue-next'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Translation helpers and the active language. */
const { t } = useI18n()

/** The four customer benefits, in display order. */
const benefits = computed(() => [
  { key: 'speed', icon: 'mdi:rocket-launch', title: t('products.benefits.speed.title'), description: t('products.benefits.speed.description') },
  { key: 'security', icon: 'mdi:shield-lock', title: t('products.benefits.security.title'), description: t('products.benefits.security.description') },
  { key: 'support', icon: 'mdi:headset', title: t('products.benefits.support.title'), description: t('products.benefits.support.description') },
  { key: 'migration', icon: 'mdi:cloud-upload', title: t('products.benefits.migration.title'), description: t('products.benefits.migration.description') },
])

/** The three reassurances under the benefits; each names the `products.benefits.additional.*` group it reads. */
const reassurances = [
  { key: 'trial', icon: CheckCircle, iconColor: 'text-rd-ok', iconBg: 'bg-rd-ok/12', hoverBorder: 'hover:border-rd-ok/40' },
  { key: 'guarantee', icon: ShieldCheck, iconColor: 'text-rd-info', iconBg: 'bg-rd-info/12', hoverBorder: 'hover:border-rd-info/40' },
  { key: 'pricing', icon: BadgeCheck, iconColor: 'text-rd-accent', iconBg: 'bg-rd-accent-soft', hoverBorder: 'hover:border-rd-accent-edge' },
]
</script>
