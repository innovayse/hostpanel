<template>
  <span ref="root" class="tabular-nums" data-testid="ui-count-up">{{ text }}</span>
</template>

<script setup lang="ts">
/**
 * UiCountUp: a number that counts up from zero the first time it is seen, and from its old value whenever it changes.
 *
 * The markup always carries the final figure: counting starts only once the browser reports the number on screen, so
 * the server render, a browser without an intersection observer and a reader who asked for less motion all see the
 * real value at once. `format` turns the running number into text (a currency, a percentage); `decimals` writes it the
 * way the active language does with that many digits; the default rounds it. `suffix` is written after the number.
 */
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'

/** Props of UiCountUp. */
interface Props {
  /** The number to count to. */
  value: number
  /** Turns the (running) number into text; rounds to a whole number when omitted. */
  format?: (value: number) => string
  /** How long one count runs, in milliseconds. */
  duration?: number
  /** Digits after the decimal point, written in the active language's way; ignored when `format` is given. */
  decimals?: number
  /** Text written after the number, such as a percent sign; part of the same text node. */
  suffix?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  format: undefined,
  duration: 1100,
  decimals: undefined,
  suffix: '',
})

/** The active language, which writes the number when `decimals` is set. */
const { locale } = useI18n()

/** The media query of a reader who asked for less motion. */
const REDUCED_MOTION_QUERY = '(prefers-reduced-motion: reduce)'

/** The number element, observed to start the count. */
const root = ref<HTMLElement | null>(null)

/** The number drawn mid-count; null shows the final value. */
const running = ref<number | null>(null)

/** Whether the first count has started, after which later changes count from the old value. */
let started = false

/** The pending animation frame, or 0. */
let frame = 0

/** Watches the number come into view. */
let observer: IntersectionObserver | null = null

/**
 * Writes a number as text: through `format` when given, in the active language with `decimals` digits when set,
 * rounded to a whole number otherwise.
 *
 * @param value - The number to write.
 * @returns The number as text, without the suffix.
 */
const formatNumber = (value: number): string => {
  if (props.format) {
    return props.format(value)
  }
  if (props.decimals !== undefined) {
    return new Intl.NumberFormat(locale.value, {
      minimumFractionDigits: props.decimals,
      maximumFractionDigits: props.decimals,
    }).format(value)
  }
  return String(Math.round(value))
}

/** The text on screen: the running number while a count runs, the final value otherwise. */
const text = computed(() => {
  const shown = running.value ?? props.value
  return `${formatNumber(Number.isFinite(shown) ? shown : 0)}${props.suffix}`
})

/**
 * Whether the reader asked for less motion.
 *
 * @returns True when animations should be skipped.
 */
const reducedMotion = (): boolean => typeof window !== 'undefined' && Boolean(window.matchMedia?.(REDUCED_MOTION_QUERY).matches)

/**
 * Ends a running count, leaving the final value on screen.
 *
 * @returns Nothing.
 */
const stop = (): void => {
  if (frame) {
    cancelAnimationFrame(frame)
    frame = 0
  }
  running.value = null
}

/**
 * Runs one count from a number to the current value, easing out towards the end.
 *
 * @param from - Where the count starts.
 * @returns Nothing.
 */
const run = (from: number): void => {
  stop()
  const to = props.value
  if (from === to) {
    return
  }
  const began = performance.now()
  /**
   * Draws one frame of the count.
   *
   * @param now - The frame's time stamp.
   * @returns Nothing.
   */
  const step = (now: number): void => {
    const progress = Math.min(1, (now - began) / props.duration)
    const eased = 1 - Math.pow(1 - progress, 3)
    running.value = from + (to - from) * eased
    if (progress < 1) {
      frame = requestAnimationFrame(step)
    } else {
      frame = 0
      running.value = null
    }
  }
  frame = requestAnimationFrame(step)
}

onMounted(() => {
  if (!root.value || typeof IntersectionObserver === 'undefined' || reducedMotion()) {
    return
  }
  observer = new IntersectionObserver((entries) => {
    if (entries.some(entry => entry.isIntersecting)) {
      started = true
      run(0)
      observer?.disconnect()
      observer = null
    }
  }, { threshold: 0.3 })
  observer.observe(root.value)
})

onUnmounted(() => {
  observer?.disconnect()
  observer = null
  stop()
})

watch(() => props.value, (next, previous) => {
  if (started && !reducedMotion()) {
    run(previous)
  }
})
</script>
