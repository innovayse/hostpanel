<template>
  <UiStack gap="none" class="rd-page" data-testid="status-page">
    <!-- Hero, with the live overall state under the title -->
    <MarketingPageHero
      :badge="t('status.badge')"
      :title="t('status.title')"
      :subtitle="t('status.subtitle')"
    >
      <!-- Loading -->
      <UiStack v-if="overviewPending" gap="md" class="mt-6 sm:mt-10" data-testid="status-loading">
        <UiSkeleton shape="block" class="h-24 rounded-2xl" />
      </UiStack>

      <!-- Error: the page itself must never pretend everything is fine -->
      <UiStack v-else-if="overviewError || !overview" gap="sm" align="start" class="rd-rise mt-6 sm:mt-10" data-testid="status-error">
        <UiAlert variant="error" class="w-full">
          {{ t('status.errorDesc') }}
        </UiAlert>
        <UiButton variant="outline" size="sm" :loading="refreshing" data-testid="status-retry" @click="refreshAll">
          {{ t('rdHome.status.retry') }}
        </UiButton>
      </UiStack>

      <StatusLiveState
        v-else
        :state="overview.overallState"
        :tone="componentStateTone(overview.overallState)"
        :label="componentStateLabel(overview.overallState)"
        :headline="overallHeadline"
        :checked-at="checkedAt"
        :refreshing="refreshing"
        @refresh="refreshAll"
      />
    </MarketingPageHero>

    <UiSection padding="md">
      <UiStack class="w-full" gap="xl">
        <template v-if="!overviewPending && overview && !overviewError">
          <!-- Three figures: average uptime on a ring, components watched, open incidents -->
          <UiGrid cols="1" gap="md" class="sm:grid-cols-3" data-testid="status-summary">
            <UiScrollReveal :step="0">
              <UiCard tone="bare" class="rd-card rd-lift h-full">
                <UiStack direction="row" align="center" gap="md">
                  <UiRing :value="averageUptime ?? 0" :size="64">
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="bold" class="font-mono text-rd-text">
                      <UiCountUp v-if="averageUptime !== null" :value="averageUptime" :decimals="1" />
                      <template v-else>—</template>
                    </UiText>
                  </UiRing>
                  <UiStack gap="none" class="min-w-0">
                    <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ t('rdHome.status.averageUptime') }}</UiText>
                    <UiText size="lg" tone="inherit" weight="bold" class="font-display text-rd-text" data-testid="status-average-uptime">
                      {{ averageUptimeText }}
                    </UiText>
                  </UiStack>
                </UiStack>
              </UiCard>
            </UiScrollReveal>
            <UiScrollReveal :step="1">
              <UiCard tone="bare" class="rd-card rd-lift h-full">
                <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ t('rdHome.status.componentsCount') }}</UiText>
                <UiText size="inherit" tone="inherit" weight="bold" class="mt-2 font-display text-2xl tracking-tight sm:text-4xl text-rd-text">
                  <UiCountUp :value="componentCount" />
                </UiText>
              </UiCard>
            </UiScrollReveal>
            <UiScrollReveal :step="2">
              <UiCard tone="bare" class="rd-card rd-lift h-full">
                <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ t('rdHome.status.incidentsOpen') }}</UiText>
                <UiStack direction="row" align="center" gap="sm" class="mt-2">
                  <UiText size="inherit" tone="inherit" weight="bold" class="font-display text-2xl tracking-tight sm:text-4xl text-rd-text">
                    <UiCountUp :value="overview.activeIncidents.length" />
                  </UiText>
                  <UiText
                    :as="UiTextTag.Span"
                    size="inherit"
                    tone="inherit"
                    :class="overview.activeIncidents.length ? 'rd-live-dot text-rd-warn' : 'h-2 w-2 rounded-full bg-rd-ok'"
                    aria-hidden="true"
                  />
                </UiStack>
              </UiCard>
            </UiScrollReveal>
          </UiGrid>

          <!-- Active incidents -->
          <UiStack v-if="overview.activeIncidents.length" gap="md" data-testid="status-active-incidents">
            <UiHeading :level="2" size="bare" class="font-display text-xl font-bold tracking-tight text-rd-text sm:text-2xl">
              {{ t('status.activeIncidents') }}
            </UiHeading>
            <UiScrollReveal v-for="(incident, index) in overview.activeIncidents" :key="incident.id" :step="index">
              <StatusIncidentCard :incident="incident" />
            </UiScrollReveal>
          </UiStack>

          <!-- Components with their uptime -->
          <UiStack gap="md" data-testid="status-components">
            <UiStack direction="row" align="center" justify="between" gap="sm" wrap>
              <UiHeading :level="2" size="bare" class="font-display text-xl font-bold tracking-tight text-rd-text sm:text-2xl">
                {{ t('status.components') }}
              </UiHeading>
              <UiSegmentedControl
                v-model="uptimeWindow"
                :options="windowOptions"
                :label="t('status.windowLabel')"
                size="sm"
                testid="status-window"
              />
            </UiStack>

            <!-- Legend of the bar colours -->
            <UiStack direction="row" wrap gap="md" class="text-xs text-rd-muted" data-testid="status-legend">
              <UiStack v-for="item in legend" :key="item.key" direction="row" align="center" gap="xs">
                <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" :class="['h-2.5 w-2.5 rounded-sm', item.fill]" aria-hidden="true" />
                <UiText :as="UiTextTag.Span" size="inherit" tone="inherit">{{ item.label }}</UiText>
              </UiStack>
            </UiStack>

            <UiEmptyState
              v-if="!overview.groups.length"
              :icon="Activity"
              :title="t('status.noComponents')"
              :description="t('rdHome.status.allClear')"
              data-testid="status-components-empty"
            />

            <UiScrollReveal v-for="(group, groupIndex) in overview.groups" :key="group.id" :step="groupIndex">
              <UiCard
                tone="bare"
                class="rd-card"
                :data-testid="`status-group-${group.id}`"
              >
                <UiHeading :level="3" size="bare" class="rd-eyebrow mb-5">{{ group.name }}</UiHeading>
                <UiStack gap="lg">
                  <UiStack
                    v-for="component in group.components"
                    :key="component.id"
                    gap="xs"
                    :data-testid="`status-component-${component.id}`"
                  >
                    <UiStack direction="row" align="center" justify="between" gap="sm">
                      <UiStack direction="row" align="center" gap="sm" class="min-w-0">
                        <UiText
                          :as="UiTextTag.Span"
                          size="inherit"
                          tone="inherit"
                          :class="['rd-live-dot', STATE_DOT[component.state] ?? 'text-rd-faint']"
                          aria-hidden="true"
                        />
                        <UiStack gap="none" class="min-w-0">
                          <UiText weight="medium" tone="inherit" class="text-rd-text" truncate>
                            {{ component.name }}
                          </UiText>
                          <UiText v-if="component.description" size="xs" tone="inherit" class="text-rd-muted">
                            {{ component.description }}
                          </UiText>
                        </UiStack>
                      </UiStack>
                      <UiBadge :variant="componentStateTone(component.state)" size="sm" rounded :data-testid="`status-component-${component.id}-state`">
                        {{ componentStateLabel(component.state) }}
                      </UiBadge>
                    </UiStack>

                    <template v-if="uptimeById.get(component.id)">
                      <StatusUptimeBars
                        :key="`${component.id}-${uptimeWindow}`"
                        :component-id="component.id"
                        :days="uptimeById.get(component.id)?.daily ?? []"
                        :label="uptimeAria(component.id)"
                        :day-title="dayTitle"
                      />
                      <UiStack direction="row" justify="between" gap="sm">
                        <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-faint">
                          {{ t('status.daysAgo', { days: uptimeWindow }) }}
                        </UiText>
                        <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="medium" class="text-rd-muted" :data-testid="`status-component-${component.id}-uptime`">
                          {{ uptimeSummary(component.id) }}
                        </UiText>
                        <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-faint">
                          {{ t('status.today') }}
                        </UiText>
                      </UiStack>
                    </template>
                  </UiStack>
                </UiStack>
              </UiCard>
            </UiScrollReveal>
          </UiStack>
        </template>

        <!-- Incident history -->
        <UiStack gap="md" data-testid="status-history">
          <UiHeading :level="2" size="bare" class="font-display text-xl font-bold tracking-tight text-rd-text sm:text-2xl">
            {{ t('status.history') }}
          </UiHeading>
          <UiAlert v-if="incidentsError" variant="error" data-testid="status-history-error">
            {{ t('status.errorDesc') }}
          </UiAlert>
          <UiEmptyState
            v-else-if="!pastIncidents.length"
            :icon="CheckCircle"
            :title="t('status.noIncidents', { days: HISTORY_DAYS })"
            data-testid="status-history-empty"
          />
          <template v-else>
            <UiScrollReveal v-for="(incident, index) in pastIncidents" :key="incident.id" :step="index">
              <StatusIncidentCard :incident="incident" />
            </UiScrollReveal>
          </template>
        </UiStack>
      </UiStack>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Public status page: the overall state live under the hero (a breathing dot, when it was read, a refresh), three
 * figures (average uptime on a ring, components watched, open incidents) that count up, every component with its
 * breathing state dot and its uptime bars growing in, the open incidents and the incident history. Anonymous by design,
 * so visitors can read it exactly when they cannot sign in. Loading shows a skeleton, a failed read an error with a
 * retry and never a false all-clear.
 */

import { Activity, CheckCircle } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import MarketingPageHero from '~/components/marketing/MarketingPageHero.vue'
import StatusIncidentCard from '~/components/status/StatusIncidentCard.vue'
import StatusLiveState from '~/components/status/StatusLiveState.vue'
import StatusUptimeBars from '~/components/status/StatusUptimeBars.vue'
import { SITE_STATUS_PATH } from '~/constants/siteRoutes'
import { useStatusStore } from '~/stores/status'
import type { SegmentedOption } from '~/types/segmentedoption'
import { SeoPageType } from '~/types/seopagetype'
import { StatusComponentState, StatusIncidentState, StatusUptimeWindow } from '~/types/statuspage'
import type { StatusComponentUptime, StatusUptimeDay } from '~/types/statuspage'
import { formatDate } from '~/utils/formatDate'
import { componentStateTone, formatUptime } from '~/utils/statusPage'
import { UiTextTag } from '~/utils/ui/enums'

/** How many days of incident history the page lists. */
const HISTORY_DAYS = 90

/** Translates a key in the active language; `locale` is that language. */
const { t, locale } = useI18n()

/** Operator-set site name that the SEO copy interpolates as `{site}`. */
const { name: siteName } = useSiteIdentity()

useSeo({
  title: t('status.seoTitle', { site: siteName.value }),
  description: t('status.subtitle'),
  type: SeoPageType.Website,
  path: SITE_STATUS_PATH
})

/** The status page state. */
const status = useStatusStore()

/** The overview, the uptime and the incident history, with the sentences of their failed reads. */
const { overview, overviewError, uptime, incidents, incidentsError } = storeToRefs(status)

/** The uptime window the reader chose. */
const uptimeWindow = ref<StatusUptimeWindow>(StatusUptimeWindow.Days90)

/** Whether the overview is being read, and how to read it again. */
const { pending: overviewPending, refresh: refreshOverview } =
  await useAsyncData('status:overview', () => status.loadOverview())

/** Reads the uptime again. */
const { refresh: refreshUptime } =
  await useAsyncData('status:uptime', () => status.loadUptime(uptimeWindow.value), { watch: [uptimeWindow] })

/** Reads the incident history again. */
const { refresh: refreshIncidents } =
  await useAsyncData('status:incidents', () => status.loadIncidents(HISTORY_DAYS))

/** Whether a manual refresh is under way. */
const refreshing = ref(false)

/** The time of day the state was last read on this device; empty on the server, which does not know the reader's clock. */
const checkedAt = ref('')

/** Writes the time of the last read in the reader's language. */
const stampCheckedAt = (): void => {
  checkedAt.value = new Intl.DateTimeFormat(locale.value, { hour: '2-digit', minute: '2-digit' }).format(new Date())
}

/** Reads the overview, the uptime and the history again. */
const refreshAll = async (): Promise<void> => {
  refreshing.value = true
  try {
    await Promise.all([refreshOverview(), refreshUptime(), refreshIncidents()])
    stampCheckedAt()
  } finally {
    refreshing.value = false
  }
}

onMounted(stampCheckedAt)

/** Colour of a component's state dot. */
const STATE_DOT: Record<StatusComponentState, string> = {
  [StatusComponentState.Operational]: 'text-rd-ok',
  [StatusComponentState.Maintenance]: 'text-rd-info',
  [StatusComponentState.Degraded]: 'text-rd-warn',
  [StatusComponentState.Outage]: 'text-rd-bad',
}

/** The colours of the uptime bars, explained; the same fills `uptimeBarClass` paints. */
const legend = computed(() => [
  { key: 'up', fill: 'bg-status-green', label: t('rdHome.status.legendUp') },
  { key: 'degraded', fill: 'bg-status-yellow', label: t('rdHome.status.legendDegraded') },
  { key: 'down', fill: 'bg-status-red', label: t('rdHome.status.legendDown') },
  { key: 'none', fill: 'bg-surface-inset', label: t('rdHome.status.legendNoData') },
])

/** The window choices, labelled in the reader's language. */
const windowOptions = computed<SegmentedOption<StatusUptimeWindow>[]>(() =>
  [StatusUptimeWindow.Days30, StatusUptimeWindow.Days60, StatusUptimeWindow.Days90].map(days => ({
    value: days,
    label: t('status.windowDays', { days }),
    testid: `status-window-${days}`
  })))

/** The uptime of each component, by id. */
const uptimeById = computed(() =>
  new Map<number, StatusComponentUptime>((uptime.value?.components ?? []).map(c => [c.id, c])))

/** How many components the page watches. */
const componentCount = computed(() =>
  (overview.value?.groups ?? []).reduce((sum, group) => sum + group.components.length, 0))

/** The mean uptime of the components that have a figure, 0 to 100; null when none has one. */
const averageUptime = computed(() => {
  const figures = (uptime.value?.components ?? [])
    .map(component => component.uptimePercent)
    .filter((percent): percent is number => percent !== null)
  return figures.length ? figures.reduce((sum, percent) => sum + percent, 0) / figures.length : null
})

/** The mean uptime written in the reader's number format, or the no-data sentence. */
const averageUptimeText = computed(() => formatUptime(averageUptime.value, locale.value) ?? t('status.noData'))

/** The resolved incidents of the history window; open ones are already shown at the top. */
const pastIncidents = computed(() =>
  (incidents.value ?? []).filter(incident => incident.state === StatusIncidentState.Resolved))

/** The sentence beside the overall badge. */
const overallHeadline = computed(() =>
  overview.value?.overallState === StatusComponentState.Operational
    ? t('status.allOperational')
    : t('status.someAffected'))

/**
 * Names a component state in the reader's language.
 *
 * @param state - The state.
 * @returns The label.
 */
const componentStateLabel = (state: StatusComponentState): string => t(`status.componentState.${state}`)

/**
 * The uptime figure under a component's bars.
 *
 * @param id - The component id.
 * @returns "99.98% uptime", or the no-data sentence.
 */
const uptimeSummary = (id: number): string => {
  const figure = formatUptime(uptimeById.value.get(id)?.uptimePercent ?? null, locale.value)
  return figure === null ? t('status.noData') : t('status.uptime', { percent: figure })
}

/**
 * The accessible name of a component's bar strip.
 *
 * @param id - The component id.
 * @returns The window and the figure, read as one sentence.
 */
const uptimeAria = (id: number): string =>
  t('status.uptimeAria', { days: uptimeWindow.value, summary: uptimeSummary(id) })

/**
 * The tooltip of one day's bar.
 *
 * @param day - The day.
 * @returns The date and its figure.
 */
const dayTitle = (day: StatusUptimeDay): string =>
  `${formatDate(day.date, locale.value)}: ${formatUptime(day.uptimePercent, locale.value) ?? t('status.noData')}`
</script>
