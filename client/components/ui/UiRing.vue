<template>
  <div ref="root" class="relative shrink-0" :style="{ width: `${size}px`, height: `${size}px` }" data-testid="ui-ring">
    <svg viewBox="0 0 36 36" class="h-full w-full -rotate-90" aria-hidden="true">
      <defs>
        <linearGradient :id="gradientId" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stop-color="var(--rd-grad-from)" />
          <stop offset="0.55" stop-color="var(--rd-grad-via)" />
          <stop offset="1" stop-color="var(--rd-grad-to)" />
        </linearGradient>
      </defs>
      <circle class="rd-ring-track" cx="18" cy="18" r="15.9" fill="none" :stroke-width="stroke" />
      <circle
        class="rd-ring-value"
        cx="18"
        cy="18"
        r="15.9"
        fill="none"
        pathLength="100"
        stroke-linecap="round"
        stroke-dasharray="100 100"
        :stroke-dashoffset="100 - drawn"
        :stroke="`url(#${gradientId})`"
        :stroke-width="stroke"
      />
    </svg>
    <div class="absolute inset-0 grid place-items-center text-center leading-tight">
      <slot />
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiRing: a round gauge drawn with the brand gradient whose arc sweeps to its value the first time it is seen, with
 * any content (the figure) centred in it through the default slot. Decorative: the slot or the text beside it says
 * the value.
 */
import { computed, onMounted, onUnmounted, ref, useId } from 'vue'

/** Props of UiRing. */
interface Props {
  /** Share filled, 0 to 100. */
  value: number
  /** Edge in pixels. */
  size?: number
  /** Stroke width in the 36-unit view box. */
  stroke?: number
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  size: 64,
  stroke: 3.4,
})

/** Unique id of the gradient, so two rings on one page never share one. */
const gradientId = `rd-ring-${useId()}`

/** The ring, observed to start the sweep. */
const root = ref<HTMLElement | null>(null)

/** Whether the arc is held at zero waiting to be seen. */
const waiting = ref(false)

/** Watches the ring come into view. */
let observer: IntersectionObserver | null = null

/** The short pause before the sweep, cleared on unmount. */
let timer: ReturnType<typeof setTimeout> | null = null

/** The arc drawn now: zero while waiting, the clamped value afterwards. */
const drawn = computed(() => (waiting.value ? 0 : Math.min(100, Math.max(0, props.value || 0))))

onMounted(() => {
  if (!root.value || typeof IntersectionObserver === 'undefined') {
    return
  }
  waiting.value = true
  observer = new IntersectionObserver((entries) => {
    if (entries.some(entry => entry.isIntersecting)) {
      timer = setTimeout(() => {
        waiting.value = false
        timer = null
      }, 150)
      observer?.disconnect()
      observer = null
    }
  }, { threshold: 0.3 })
  observer.observe(root.value)
})

onUnmounted(() => {
  observer?.disconnect()
  observer = null
  if (timer) {
    clearTimeout(timer)
    timer = null
  }
})
</script>
