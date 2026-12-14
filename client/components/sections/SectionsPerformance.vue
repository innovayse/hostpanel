<template>
  <UiSection v-if="stats.length" :contained="false" padding="lg" class="relative isolate overflow-hidden border-y border-rd-line bg-rd-surface-2" data-testid="sections-performance">
    <MarketingGlow :grid="false" />
    <UiContainer>
      <UiScrollReveal>
        <ClassicSectionHeader
          class="mb-6 sm:mb-12"
          :eyebrow="$t('hostingSections.performance.badge')"
          :title="$t('hostingSections.performance.title')"
          :subtitle="$t('hostingSections.performance.subtitle')"
        />
      </UiScrollReveal>

      <UiBalancedGrid :count="stats.length" data-testid="sections-performance-grid">
        <UiScrollReveal v-for="(stat, index) in stats" :key="stat.key" :step="index + 1" class="h-full">
          <UiCard
            tone="bare"
            class="rd-card rd-lift rd-spot group h-full text-center"
            :data-testid="`performance-${stat.key}`"
          >
            <UiStack align="center" gap="sm">
              <ClassicIconTile :icon="STAT_ICONS[stat.key]" class="!h-14 !w-14 !rounded-2xl transition-transform duration-300 group-hover:scale-110" />
              <UiText :as="UiTextTag.P" tone="inherit" size="inherit" weight="bold" class="rd-grad-text font-display text-xl tracking-tight sm:text-4xl md:text-5xl" :data-testid="`performance-value-${stat.key}`">
                <MarketingFigure :value="stat.value" />
              </UiText>
              <UiText tone="inherit" size="sm" class="text-rd-muted">{{ $t(`hostingSections.performance.stats.${stat.key}`) }}</UiText>
            </UiStack>
          </UiCard>
        </UiScrollReveal>
      </UiBalancedGrid>
    </UiContainer>
  </UiSection>
</template>

<script setup lang="ts">
/**
 * Performance section: the figures the operator publishes (uptime, response time, sites hosted, support response) as
 * large gradient numbers that count up the first time they are seen, on cards that rise in one after another, lift on
 * hover and follow the pointer with a soft spotlight. Only set figures show; with none the section renders nothing.
 */
import MarketingFigure from '~/components/marketing/MarketingFigure.vue'
import MarketingGlow from '~/components/marketing/MarketingGlow.vue'
import { PerformanceStatKey } from '~/constants/performanceStatKey'
import { UiTextTag } from '~/utils/ui/enums'

/** The published figures, in display order. */
const stats = usePerformanceStats()

/** Icon of each figure. */
const STAT_ICONS: Record<PerformanceStatKey, string> = {
  [PerformanceStatKey.Uptime]: 'mdi:server-network',
  [PerformanceStatKey.ResponseTime]: 'mdi:speedometer',
  [PerformanceStatKey.SitesHosted]: 'mdi:web',
  [PerformanceStatKey.SupportResponse]: 'mdi:timer-outline',
}
</script>
