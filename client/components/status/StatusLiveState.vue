<template>
  <UiStack
    direction="row"
    align="center"
    gap="md"
    wrap
    class="rd-glass-card rd-rise mt-6 rounded-2xl p-4 shadow-[var(--rd-shadow-3)] [animation-delay:200ms] sm:mt-10 sm:p-6"
    :class="STATE_EDGE[state] ?? ''"
    data-testid="status-overall"
  >
    <!-- The state dot breathes while the page is live; its halo carries the state colour. -->
    <UiTile size="xl" rounded :class="['relative shrink-0', STATE_FILL[state] ?? 'bg-rd-surface-3']">
      <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" :class="['rd-live-dot h-3 w-3', STATE_TEXT[state] ?? 'text-rd-faint']" aria-hidden="true" />
    </UiTile>
    <UiStack gap="none" class="min-w-0 flex-1">
      <UiStack direction="row" align="center" gap="sm" wrap>
        <UiBadge :variant="tone" rounded data-testid="status-overall-badge">
          {{ label }}
        </UiBadge>
        <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="rd-eyebrow">{{ $t('rdHome.status.live') }}</UiText>
      </UiStack>
      <UiHeading :level="UiHeadingLevel.H2" size="bare" class="mt-1 font-display text-lg font-bold tracking-tight text-rd-text sm:text-2xl">
        {{ headline }}
      </UiHeading>
      <UiText v-if="checkedAt" size="xs" tone="inherit" class="mt-1 text-rd-faint" data-testid="status-checked-at">
        {{ $t('rdHome.status.checkedAt', { time: checkedAt }) }}
      </UiText>
    </UiStack>
    <UiIconButton
      :icon="refreshing ? Loader2 : RefreshCw"
      :label="$t('rdHome.status.refresh')"
      variant="subtle"
      :disabled="refreshing"
      :class="refreshing ? '[&>svg]:animate-spin' : ''"
      testid="status-refresh"
      @click="$emit('refresh')"
    />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * StatusLiveState: the overall state of the status page as a frosted card under the hero: a breathing dot in the
 * state's colour, the state badge, the headline ("All systems operational" or "Some systems are affected"), when the
 * page last read the state, and a refresh button that asks the page to read it again.
 */
import { Loader2, RefreshCw } from 'lucide-vue-next'
import { StatusComponentState } from '~/types/statuspage'
import type { UiTone } from '~/utils/ui/enums'
import { UiHeadingLevel, UiTextTag } from '~/utils/ui/enums'

/** Props of StatusLiveState. */
interface Props {
  /** The overall state. */
  state: StatusComponentState
  /** The badge tone of the state. */
  tone: UiTone
  /** The state's name in the reader's language. */
  label: string
  /** The sentence beside the badge. */
  headline: string
  /** When the state was read, as a time of day; empty until known. */
  checkedAt?: string
  /** Whether a refresh is under way. */
  refreshing?: boolean
}

withDefaults(defineProps<Props>(), {
  checkedAt: '',
  refreshing: false,
})

/** Events of StatusLiveState. */
defineEmits<{
  /** The reader asked to read the state again. */
  refresh: []
}>()

/** Soft fill of the dot's tile per state. */
const STATE_FILL: Record<StatusComponentState, string> = {
  [StatusComponentState.Operational]: 'bg-rd-ok/15',
  [StatusComponentState.Maintenance]: 'bg-rd-info/15',
  [StatusComponentState.Degraded]: 'bg-rd-warn/15',
  [StatusComponentState.Outage]: 'bg-rd-bad/15',
}

/** Colour of the dot per state. */
const STATE_TEXT: Record<StatusComponentState, string> = {
  [StatusComponentState.Operational]: 'text-rd-ok',
  [StatusComponentState.Maintenance]: 'text-rd-info',
  [StatusComponentState.Degraded]: 'text-rd-warn',
  [StatusComponentState.Outage]: 'text-rd-bad',
}

/** A coloured left edge on the card per state; the healthy state keeps the plain edge. */
const STATE_EDGE: Record<StatusComponentState, string> = {
  [StatusComponentState.Operational]: '',
  [StatusComponentState.Maintenance]: 'border-l-4 border-l-rd-info',
  [StatusComponentState.Degraded]: 'border-l-4 border-l-rd-warn',
  [StatusComponentState.Outage]: 'border-l-4 border-l-rd-bad',
}
</script>
