<template>
  <component :is="as" :class="classes">
    <slot />
  </component>
</template>

<script setup lang="ts">
/**
 * UiReveal: lets its content rise into place when the page draws it, a short fade and lift, so a screen arrives as one
 * calm movement instead of everything popping in at once. `step` staggers siblings: each step starts a little later.
 *
 * The motion runs in CSS (`animate-rise`), so the content is in the server markup and visible without script, and the
 * duration is the `--duration-slow` token that reduced motion already makes instant.
 */
import { computed } from 'vue'

/** Props of UiReveal. */
interface Props {
  /** Place among its siblings, 0 to 8; each step starts the entrance 60 ms later. */
  step?: number
  /** Element or component the wrapper renders as. */
  as?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  step: 0,
  as: 'div',
})

/** Delay per step, as complete utilities so Tailwind emits them. */
const DELAYS: readonly string[] = [
  '[animation-delay:0ms]', '[animation-delay:60ms]', '[animation-delay:120ms]', '[animation-delay:180ms]', '[animation-delay:240ms]',
  '[animation-delay:300ms]', '[animation-delay:360ms]', '[animation-delay:420ms]', '[animation-delay:480ms]',
]

/** Class list: the entrance and the delay of the step, clamped to the known steps. */
const classes = computed(() => `animate-rise ${DELAYS[Math.min(DELAYS.length - 1, Math.max(0, Math.round(props.step)))]}`)
</script>
