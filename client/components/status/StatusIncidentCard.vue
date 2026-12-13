<template>
  <UiCard tone="bare" padding="md" class="rd-card rd-lift" :data-testid="`status-incident-${incident.id}`">
    <UiStack gap="sm">
      <UiStack direction="row" align="center" justify="between" gap="sm" wrap>
        <UiStack direction="row" align="center" gap="sm" class="min-w-0">
          <UiText
            :as="UiTextTag.Span"
            size="inherit"
            tone="inherit"
            :class="[incident.resolvedAt ? 'h-2 w-2 rounded-full bg-rd-ok' : 'rd-live-dot text-rd-warn', 'shrink-0']"
            aria-hidden="true"
          />
          <UiHeading :level="3" size="bare" class="truncate text-base font-semibold text-rd-text">
            {{ incident.title }}
          </UiHeading>
        </UiStack>
        <UiBadge :variant="incidentStateTone(incident.state)" size="sm" rounded :data-testid="`status-incident-${incident.id}-state`">
          {{ t(`status.incidentState.${incident.state}`) }}
        </UiBadge>
      </UiStack>
      <UiText size="xs" tone="inherit" class="text-rd-faint">
        {{ period }}
      </UiText>
      <!-- The timeline: a gradient rail with one node per update, newest first. -->
      <UiList ordered list-style="bare" class="relative ml-1 flex flex-col gap-3 border-l-2 border-rd-line pl-5">
        <UiListItem
          v-for="update in incident.updates"
          :key="update.id"
          class="relative flex flex-col"
          :data-testid="`status-incident-update-${update.id}`"
        >
          <UiDecor class="-left-[27px] top-1.5 h-3 w-3 rounded-full border-2 border-rd-surface bg-rd-accent" />
          <UiText size="sm" tone="inherit" class="text-rd-text">
            <UiText :as="UiTextTag.Span" size="sm" tone="inherit" weight="semibold">{{ t(`status.incidentState.${update.state}`) }}</UiText>
            — {{ update.message }}
          </UiText>
          <UiText size="xs" tone="inherit" class="text-rd-faint">
            {{ formatDateTime(update.createdAt, locale) }}
          </UiText>
        </UiListItem>
      </UiList>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * One incident of the status page on a redesigned card that lifts on hover: a dot (breathing while the incident is
 * open, a calm green once resolved), its headline, its state and the timeline of updates on a rail, newest first.
 * Messages are rendered as text, never as HTML.
 */

import type { StatusIncident } from '~/types/statuspage'
import { formatDateTime } from '~/utils/formatDate'
import { incidentStateTone } from '~/utils/statusPage'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of StatusIncidentCard. */
const props = defineProps<{
  /** The incident to show. */
  incident: StatusIncident
}>()

/** Translates a key in the active language; `locale` is that language. */
const { t, locale } = useI18n()

/** When the incident started and, once resolved, when it ended. */
const period = computed(() =>
  props.incident.resolvedAt
    ? t('status.period', { start: formatDateTime(props.incident.startedAt, locale.value), end: formatDateTime(props.incident.resolvedAt, locale.value) })
    : t('status.since', { start: formatDateTime(props.incident.startedAt, locale.value) }))
</script>
