<template>
  <UiBlock
    class="status-bars flex h-9 w-full items-end gap-[2px]"
    role="img"
    :aria-label="label"
    :data-testid="`status-component-${componentId}-bars`"
  >
    <UiBlock
      v-for="(day, index) in days"
      :key="day.date"
      class="status-bar h-full min-w-0 flex-1 rounded-[3px] transition-[transform,opacity] duration-150 hover:scale-y-110 hover:opacity-80"
      :class="uptimeBarClass(day.uptimePercent)"
      :style="{ animationDelay: `${Math.min(index, MAX_STAGGER) * STAGGER_MS}ms` }"
      :title="dayTitle(day)"
      :data-testid="`status-component-${componentId}-bar`"
    />
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * StatusUptimeBars: one component's uptime as a strip of day bars that grow up from the base one after another when
 * the page draws (all at once for a reader who asked for less motion). Each bar is coloured by the day's share of
 * successful checks and names the date and the figure in its tooltip; the strip as a whole is one image with a
 * sentence for assistive technology.
 */
import type { StatusUptimeDay } from '~/types/statuspage'
import { uptimeBarClass } from '~/utils/statusPage'

/** Props of StatusUptimeBars. */
interface Props {
  /** The component the bars belong to, for the test ids. */
  componentId: number
  /** The days of the window, oldest first. */
  days: StatusUptimeDay[]
  /** The accessible name of the strip. */
  label: string
  /** Writes the tooltip of one day. */
  dayTitle: (day: StatusUptimeDay) => string
}

defineProps<Props>()

/** Delay between two neighbouring bars, in milliseconds. */
const STAGGER_MS = 8

/** The bar after which the stagger stops growing, so a long window never waits for its tail. */
const MAX_STAGGER = 90
</script>

<style scoped>
.status-bar {
  transform-origin: bottom;
  animation: status-bar-grow 0.5s cubic-bezier(0.2, 0.8, 0.2, 1) both;
}

@keyframes status-bar-grow {
  from {
    transform: scaleY(0.15);
    opacity: 0;
  }
}

@media (prefers-reduced-motion: reduce) {
  .status-bar {
    animation: none;
  }
}
</style>
