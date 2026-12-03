<template>
  <UiStack gap="none" data-testid="status-page">
    <!-- Hero -->
    <UiPageHero
      :badge="t('status.badge')"
      :title="t('status.title')"
      :subtitle="t('status.subtitle')"
    />

    <UiSection padding="md">
      <UiStack class="w-full" gap="lg">
        <!-- Loading -->
        <UiStack v-if="overviewPending" gap="md" data-testid="status-loading">
          <UiSkeleton v-for="i in 3" :key="i" shape="block" class="h-24" />
        </UiStack>

        <!-- Error: the page itself must never pretend everything is fine -->
        <UiAlert v-else-if="overviewError || !overview" variant="error" data-testid="status-error">
          {{ t('status.errorDesc') }}
        </UiAlert>

        <template v-else>
          <!-- Overall state -->
          <UiCard padding="md" data-testid="status-overall">
            <UiStack direction="row" align="center" gap="sm" wrap>
              <UiBadge :variant="componentStateTone(overview.overallState)" rounded data-testid="status-overall-badge">
                {{ componentStateLabel(overview.overallState) }}
              </UiBadge>
              <UiHeading :level="2" size="subsection">
                {{ overallHeadline }}
              </UiHeading>
            </UiStack>
          </UiCard>

          <!-- Active incidents -->
          <UiStack v-if="overview.activeIncidents.length" gap="md" data-testid="status-active-incidents">
            <UiHeading :level="2" size="section">
              {{ t('status.activeIncidents') }}
            </UiHeading>
            <StatusIncidentCard
              v-for="incident in overview.activeIncidents"
              :key="incident.id"
              :incident="incident"
            />
          </UiStack>

          <!-- Components with their uptime -->
          <UiStack gap="md" data-testid="status-components">
            <UiStack direction="row" align="center" justify="between" gap="sm" wrap>
              <UiHeading :level="2" size="section">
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

            <UiEmptyState
              v-if="!overview.groups.length"
              :icon="Activity"
              :title="t('status.noComponents')"
              data-testid="status-components-empty"
            />

            <UiCard
              v-for="group in overview.groups"
              :key="group.id"
              :title="group.name"
              padding="md"
              :data-testid="`status-group-${group.id}`"
            >
              <UiStack gap="lg">
                <UiStack
                  v-for="component in group.components"
                  :key="component.id"
                  gap="xs"
                  :data-testid="`status-component-${component.id}`"
                >
                  <UiStack direction="row" align="center" justify="between" gap="sm">
                    <UiStack gap="none" class="min-w-0">
                      <UiText weight="medium" truncate>
                        {{ component.name }}
                      </UiText>
                      <UiText v-if="component.description" size="xs" tone="muted">
                        {{ component.description }}
                      </UiText>
                    </UiStack>
                    <UiBadge :variant="componentStateTone(component.state)" size="sm" rounded :data-testid="`status-component-${component.id}-state`">
                      {{ componentStateLabel(component.state) }}
                    </UiBadge>
                  </UiStack>

                  <template v-if="uptimeById.get(component.id)">
                    <UiBlock
                      class="flex h-8 w-full items-stretch gap-px"
                      role="img"
                      :aria-label="uptimeAria(component.id)"
                      :data-testid="`status-component-${component.id}-bars`"
                    >
                      <UiBlock
                        v-for="day in uptimeById.get(component.id)?.daily"
                        :key="day.date"
                        class="min-w-0 flex-1 rounded-sm"
                        :class="uptimeBarClass(day.uptimePercent)"
                        :title="dayTitle(day)"
                        :data-testid="`status-component-${component.id}-bar`"
                      />
                    </UiBlock>
                    <UiStack direction="row" justify="between" gap="sm">
                      <UiText :as="UiTextTag.Span" size="xs" tone="muted">
                        {{ t('status.daysAgo', { days: uptimeWindow }) }}
                      </UiText>
                      <UiText :as="UiTextTag.Span" size="xs" tone="muted" :data-testid="`status-component-${component.id}-uptime`">
                        {{ uptimeSummary(component.id) }}
                      </UiText>
                      <UiText :as="UiTextTag.Span" size="xs" tone="muted">
                        {{ t('status.today') }}
                      </UiText>
                    </UiStack>
                  </template>
                </UiStack>
              </UiStack>
            </UiCard>
          </UiStack>
        </template>

        <!-- Incident history -->
        <UiStack gap="md" data-testid="status-history">
          <UiHeading :level="2" size="section">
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
            <StatusIncidentCard
              v-for="incident in pastIncidents"
              :key="incident.id"
              :incident="incident"
            />
          </template>
        </UiStack>
      </UiStack>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Public status page: the overall state, every component with its uptime bars, the open
 * incidents and the incident history. Anonymous by design, so visitors can read it exactly
 * when they cannot sign in.
 */

import { Activity, CheckCircle } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import StatusIncidentCard from '~/components/status/StatusIncidentCard.vue'
import { SITE_STATUS_PATH } from '~/constants/siteRoutes'
import { useStatusStore } from '~/stores/status'
import type { SegmentedOption } from '~/types/segmentedoption'
import { SeoPageType } from '~/types/seopagetype'
import { StatusComponentState, StatusIncidentState, StatusUptimeWindow } from '~/types/statuspage'
import type { StatusComponentUptime, StatusUptimeDay } from '~/types/statuspage'
import { formatDate } from '~/utils/formatDate'
import { componentStateTone, formatUptime, uptimeBarClass } from '~/utils/statusPage'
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

const { pending: overviewPending } =
  await useAsyncData('status:overview', () => status.loadOverview())

await useAsyncData('status:uptime', () => status.loadUptime(uptimeWindow.value), { watch: [uptimeWindow] })

await useAsyncData('status:incidents', () => status.loadIncidents(HISTORY_DAYS))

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
