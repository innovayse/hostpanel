<template>
  <div
    ref="root"
    class="rd-meter"
    :class="toneClass"
    role="progressbar"
    :aria-valuenow="clamped"
    aria-valuemin="0"
    aria-valuemax="100"
    :aria-label="label"
    data-testid="ui-meter"
  >
    <span class="rd-meter-fill" :style="{ width: `${drawn}%` }" />
  </div>
</template>

<script setup lang="ts">
/**
 * UiMeter: a thin usage bar whose fill grows from empty to its value the first time it is seen.
 *
 * The server markup and a browser without an observer draw the value at once; reduced motion drops the transition in CSS.
 * The tone colours the fill: `auto` picks green, amber or red from the value (under 60, under 85, above).
 */
import { computed, onMounted, onUnmounted, ref } from 'vue'

/** Props of UiMeter. */
interface Props {
  /** Share used, 0 to 100. */
  value: number
  /** Colour of the fill; `auto` reads it from the value, `accent` is the brand colour, `grad` the brand gradient. */
  tone?: 'auto' | 'accent' | 'grad' | 'ok' | 'warn' | 'bad'
  /** Accessible name of the bar. */
  label?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  tone: 'accent',
  label: undefined,
})

/** Share above which `auto` turns amber. */
const WARN_AT = 60

/** Share above which `auto` turns red. */
const BAD_AT = 85

/** The bar, observed to start the fill. */
const root = ref<HTMLElement | null>(null)

/** Whether the fill is held at zero waiting to be seen; false on the server, so the markup carries the value. */
const waiting = ref(false)

/** Watches the bar come into view. */
let observer: IntersectionObserver | null = null

/** The value kept within 0 to 100. */
const clamped = computed(() => Math.round(Math.min(100, Math.max(0, props.value || 0))))

/** The width drawn now: zero while waiting to be seen, the value afterwards. */
const drawn = computed(() => (waiting.value ? 0 : clamped.value))

/** The tone class of the fill. */
const toneClass = computed(() => {
  if (props.tone === 'auto') {
    if (clamped.value >= BAD_AT) {
      return 'is-bad'
    }
    return clamped.value >= WARN_AT ? 'is-warn' : 'is-ok'
  }
  return props.tone === 'accent' ? '' : `is-${props.tone}`
})

onMounted(() => {
  if (!root.value || typeof IntersectionObserver === 'undefined') {
    return
  }
  waiting.value = true
  observer = new IntersectionObserver((entries) => {
    if (entries.some(entry => entry.isIntersecting)) {
      requestAnimationFrame(() => {
        waiting.value = false
      })
      observer?.disconnect()
      observer = null
    }
  }, { threshold: 0.3 })
  observer.observe(root.value)
})

onUnmounted(() => {
  observer?.disconnect()
  observer = null
})
</script>
