<template>
  <UiSection :contained="false" padding="none" class="relative isolate overflow-hidden border-b border-rd-line" data-testid="sections-hero">
    <MarketingGlow />
    <UiContainer class="relative py-10 sm:py-20 md:py-28">
      <UiStack gap="none" align="center" class="text-center">
        <!-- Eyebrow badge: the operator's line when set -->
        <UiText :as="UiTextTag.Span" tone="inherit" size="inherit" class="rd-chip rd-rise mb-7 text-rd-accent" data-testid="hero-badge">
          <UiBlock as="span" class="rd-live-dot" aria-hidden="true" />
          {{ badge }}
        </UiText>

        <UiHeading
          :level="UiHeadingLevel.H1"
          size="bare"
          class="rd-rise mx-auto max-w-[75ch] break-words font-display text-2xl font-bold leading-[1.05] tracking-tight text-rd-text [animation-delay:80ms] sm:text-5xl lg:text-7xl"
        >
          <UiBlock as="span" class="rd-grad-text">{{ $t('hero.title') }}</UiBlock>
        </UiHeading>

        <UiText size="lg" tone="inherit" class="rd-rise mx-auto mt-4 max-w-[75ch] text-base text-rd-muted sm:mt-6 sm:text-lg [animation-delay:160ms] md:text-xl">
          {{ $t('hero.subtitle') }}
        </UiText>

        <!-- Main action: the domain search, on a frosted panel -->
        <UiStack gap="xs" class="rd-glass-card rd-rise mt-6 w-full max-w-2xl sm:mt-10 rounded-2xl p-3 text-left shadow-[var(--rd-shadow-3)] [animation-delay:240ms] max-sm:border-0 max-sm:bg-transparent max-sm:p-0 max-sm:shadow-none sm:p-4">
          <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow px-1">{{ $t('rdHome.hero.searchLabel') }}</UiText>
          <SectionsDomainSearch />
        </UiStack>

        <!-- Secondary action -->
        <UiButton
          :to="localePath(SITE_HOSTING_PATH)"
          variant="bare"
          size="lg"
          class="rd-btn-brand rd-rise group mt-6 self-center rounded-xl px-6 font-semibold [animation-delay:320ms]"
          data-testid="hero-secondary"
        >
          {{ $t('cta.button') }}
          <ArrowRight :size="18" :stroke-width="2" class="ml-2 transition-transform duration-200 group-hover:translate-x-1" />
        </UiButton>

        <!-- Figures: only the ones the operator configured; each counts up the first time it is seen -->
        <UiGrid
          v-if="stats.length > 0"
          cols="1"
          gap="md"
          :class="['mt-8 w-full max-w-3xl sm:mt-14', STAT_COLUMNS[Math.min(stats.length, 3)]]"
          data-testid="hero-stats"
        >
          <UiScrollReveal
            v-for="(stat, index) in stats"
            :key="stat.label"
            :step="index"
            class="rd-glass-card rd-lift rounded-2xl p-4 sm:px-5"
            data-testid="ui-stat-group-item"
          >
            <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" weight="bold" class="block font-display text-xl tracking-tight sm:text-3xl text-rd-text">
              <MarketingFigure :value="stat.value" />
            </UiText>
            <UiText :as="UiTextTag.Span" size="sm" tone="inherit" class="mt-1 block text-rd-muted">{{ stat.label }}</UiText>
          </UiScrollReveal>
        </UiGrid>
      </UiStack>
    </UiContainer>
  </UiSection>
</template>

<script setup lang="ts">
/**
 * Hero of the home page when no product slide is configured: a large headline in the brand gradient over two drifting
 * brand glows and a faded grid, the domain search on a frosted panel as the main action, "See hosting plans" as the
 * secondary one and the operator's headline figures (`portal.stats.*`, each left out while empty) on glass tiles that
 * rise into place and count up. The badge line is the operator's `portal.hero.badge` setting when set, the translated
 * default otherwise.
 */

import { ArrowRight } from 'lucide-vue-next'
import MarketingFigure from '~/components/marketing/MarketingFigure.vue'
import MarketingGlow from '~/components/marketing/MarketingGlow.vue'
import { PortalSettingKey } from '~/constants/portalSettingKey'
import { SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import { UiHeadingLevel, UiTextTag } from '~/utils/ui/enums'

/** Where a headline figure's value and caption come from. */
interface StatDefinition {
  /** Setting that holds the figure. */
  settingKey: PortalSettingKey
  /** Runtime-config fallback of the setting. */
  envKey: string
  /** Locale key of the caption. */
  labelKey: string
}

/** The headline figures, in display order. */
const STAT_DEFINITIONS: StatDefinition[] = [
  { settingKey: PortalSettingKey.StatsClients, envKey: 'portalStatsClients', labelKey: 'hero.stats.clients' },
  { settingKey: PortalSettingKey.StatsUptime, envKey: 'portalStatsUptime', labelKey: 'hero.stats.uptime' },
  { settingKey: PortalSettingKey.StatsRegions, envKey: 'portalStatsRegions', labelKey: 'hero.stats.regions' },
]

/** Column count of the figure tiles from `sm` up, by how many there are; literal classes so Tailwind emits them. */
const STAT_COLUMNS: Record<number, string> = {
  1: 'sm:grid-cols-1 max-w-xs',
  2: 'sm:grid-cols-2',
  3: 'sm:grid-cols-3',
}

/** Translation helpers and the active language. */
const { t } = useI18n()
/** Operator settings, with their runtime-config fallbacks. */
const { get } = usePortalSettings()
/** Prefixes a path with the active language. */
const localePath = useLocalePath()

/** The badge line: the operator's setting, or the translated default. */
const badge = computed(() => get(PortalSettingKey.HeroBadge, 'portalHeroBadge') || t('hero.badge'))

/** The figures the operator configured; one that is empty is left out. */
const stats = computed(() => STAT_DEFINITIONS.flatMap((definition) => {
  const value = get(definition.settingKey, definition.envKey)
  return value === '' ? [] : [{ value, label: t(definition.labelKey) }]
}))
</script>
