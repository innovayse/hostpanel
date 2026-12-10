<template>
  <svg
    ref="root"
    :viewBox="`0 0 ${WIDTH} ${HEIGHT}`"
    preserveAspectRatio="none"
    class="block w-full overflow-visible"
    aria-hidden="true"
    data-testid="ui-sparkline"
  >
    <defs>
      <linearGradient :id="fillId" x1="0" x2="0" y1="0" y2="1">
        <stop offset="0" :stop-color="color" stop-opacity="0.25" />
        <stop offset="1" :stop-color="color" stop-opacity="0" />
      </linearGradient>
    </defs>
    <path v-if="line" :d="`${line} L ${WIDTH} ${HEIGHT} L 0 ${HEIGHT} Z`" :fill="`url(#${fillId})`" />
    <path
      v-if="line"
      :d="line"
      fill="none"
      :stroke="color"
      stroke-width="2"
      stroke-linecap="round"
      stroke-linejoin="round"
      vector-effect="non-scaling-stroke"
      pathLength="1"
      class="transition-[stroke-dashoffset] duration-[1400ms] ease-out motion-reduce:transition-none"
      stroke-dasharray="1"
      :stroke-dashoffset="drawn ? 0 : 1"
    />
  </svg>
</template>

<script setup lang="ts">
/**
 * UiSparkline: a small trend line with a soft fill under it that draws itself from left to right the first time it is
 * seen. Decorative (`aria-hidden`): the figure beside it carries the meaning. Fewer than two points draw nothing.
 */
import { computed, onMounted, onUnmounted, ref, useId } from 'vue'

/** Props of UiSparkline. */
interface Props {
  /** The values, oldest first. */
  points: number[]
  /** Stroke colour, any CSS colour; the redesign accent when omitted. */
  color?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  color: 'var(--rd-accent)',
})

/** Width of the view box. */
const WIDTH = 120

/** Height of the view box. */
const HEIGHT = 36

/** Unique id of the fill gradient. */
const fillId = `rd-spark-${useId()}`

/** The line, observed to start the drawing. */
const root = ref<SVGElement | null>(null)

/** Whether the line is drawn; true on the server so the markup carries the whole line. */
const drawn = ref(true)

/** Watches the line come into view. */
let observer: IntersectionObserver | null = null

/** The path of the line through the points, scaled to the box with a little headroom. */
const line = computed(() => {
  const values = props.points
  if (values.length < 2) {
    return ''
  }
  const max = Math.max(...values)
  const min = Math.min(...values)
  const span = max - min || 1
  return values
    .map((value, index) => {
      const x = index * (WIDTH / (values.length - 1))
      const y = HEIGHT - 3 - ((value - min) / span) * (HEIGHT - 6)
      return `${index ? 'L' : 'M'}${x.toFixed(1)} ${y.toFixed(1)}`
    })
    .join(' ')
})

onMounted(() => {
  if (!root.value || typeof IntersectionObserver === 'undefined') {
    return
  }
  drawn.value = false
  observer = new IntersectionObserver((entries) => {
    if (entries.some(entry => entry.isIntersecting)) {
      requestAnimationFrame(() => {
        drawn.value = true
      })
      observer?.disconnect()
      observer = null
    }
  })
  observer.observe(root.value)
})

onUnmounted(() => {
  observer?.disconnect()
  observer = null
})
</script>
