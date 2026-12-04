<template>
  <UiCard padding="md" :data-testid="`status-incident-${incident.id}`">
    <UiStack gap="sm">
      <UiStack direction="row" align="center" justify="between" gap="sm" wrap>
        <UiHeading :level="3" size="subsection">
          {{ incident.title }}
        </UiHeading>
        <UiBadge :variant="incidentStateTone(incident.state)" size="sm" rounded :data-testid="`status-incident-${incident.id}-state`">
          {{ t(`status.incidentState.${incident.state}`) }}
        </UiBadge>
      </UiStack>
      <UiText size="xs" tone="muted">
        {{ period }}
      </UiText>
      <UiList ordered list-style="bare" class="flex flex-col gap-2 border-l border-border pl-4">
        <UiListItem
          v-for="update in incident.updates"
          :key="update.id"
          class="flex flex-col"
          :data-testid="`status-incident-update-${update.id}`"
        >
          <UiText size="sm">
            <UiText :as="UiTextTag.Span" size="sm" weight="semibold">{{ t(`status.incidentState.${update.state}`) }}</UiText>
            — {{ update.message }}
          </UiText>
          <UiText size="xs" tone="muted">
            {{ formatDateTime(update.createdAt, locale) }}
          </UiText>
        </UiListItem>
      </UiList>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * One incident of the status page: its headline, its state and the timeline of updates, newest first.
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
