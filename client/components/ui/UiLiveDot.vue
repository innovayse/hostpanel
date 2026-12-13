<template>
  <span class="relative inline-flex h-2 w-2 shrink-0" aria-hidden="true" data-testid="ui-live-dot">
    <span v-if="live" :class="['absolute inset-0 rounded-full animate-ping motion-reduce:hidden', colour]" />
    <span :class="['relative inline-flex h-2 w-2 rounded-full', colour]" />
  </span>
</template>

<script setup lang="ts">
/**
 * UiLiveDot: a status dot that breathes while the thing it marks is live, a soft halo that grows and fades. A still dot
 * otherwise. Decorative: the text beside it names the state. The halo is hidden when the reader asked for less motion.
 */
import { computed } from 'vue'
import { UiTone } from '~/utils/ui/enums'

/** Props of UiLiveDot. */
interface Props {
  /** Meaning of the dot; picks its colour. */
  tone?: `${UiTone}`
  /** Whether the halo pulses. */
  live?: boolean
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  tone: UiTone.Success,
  live: true,
})

/** Fill per tone. */
const COLOURS: Record<UiTone, string> = {
  [UiTone.Default]: 'bg-text-muted',
  [UiTone.Primary]: 'bg-primary-500',
  [UiTone.Secondary]: 'bg-secondary-500',
  [UiTone.Success]: 'bg-status-green',
  [UiTone.Warning]: 'bg-status-yellow',
  [UiTone.Danger]: 'bg-status-red',
  [UiTone.Info]: 'bg-status-blue',
}

/** Fill of the dot and its halo. */
const colour = computed(() => COLOURS[props.tone as UiTone])
</script>
