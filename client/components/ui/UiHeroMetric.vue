<template>
  <div ref="root" :class="FRAME_CLASSES" :data-testid="testid">
    <UiDecor class="inset-x-0 top-0 h-px bg-gradient-brand opacity-0 transition-opacity duration-base group-hover:opacity-100" />
    <div class="flex items-start justify-between gap-3">
      <span class="min-w-0 hyphens-auto text-xs font-semibold uppercase leading-tight tracking-normal sm:truncate sm:tracking-wide text-rd-faint">{{ label }}</span>
      <span :class="tileClasses" aria-hidden="true">
        <component :is="icon ?? Activity" :size="18" :stroke-width="2" />
      </span>
    </div>
    <UiSkeleton v-if="loading" shape="block" class="mt-2 h-8 w-24" />
    <span
      v-else
      class="mt-0.5 block break-words sm:mt-1 sm:truncate font-display text-xl font-bold tabular-nums tracking-tight text-rd-text sm:text-2xl lg:text-[1.75rem]"
      :data-testid="testid ? `${testid}-value` : undefined"
    >
      {{ shown }}
    </span>
    <span v-if="hint && !loading" class="mt-1 flex items-center gap-1.5 text-xs sm:mt-1.5 text-rd-faint">
      <UiLiveDot v-if="pulse" :tone="tone" />
      <span class="min-w-0 sm:truncate">{{ hint }}</span>
    </span>
  </div>
</template>

<script setup lang="ts">
/**
 * UiHeroMetric. One headline figure of a page hero (`UiPageHeroBand`): a caption, the figure in the display face and an
 * optional tinted icon and hint line (with a breathing dot when the figure needs the reader).
 *
 * The figure counts up from zero the first time the tile comes into view. The markup always carries the final figure:
 * the count only starts once the browser reports the tile on screen, so the server render, a browser without an
 * intersection observer, a reader who asked for less motion and the unit tests all see the real value at once.
 */
import type { Component } from 'vue'
import { Activity } from 'lucide-vue-next'
import { UiTone } from '~/utils/ui/enums'
import { ICON_TONE_CLASSES } from '~/utils/ui/tones'

/** Props of UiHeroMetric. */
interface Props {
  /** What the figure is. */
  label: string
  /** The figure as a number; it is what counts up. */
  value: number
  /** Turns the (running) number into the text shown, e.g. an amount with its currency; a plain integer otherwise. */
  format?: (value: number) => string
  /** Lucide icon of the tinted tile; a neutral activity glyph when omitted, so no tile is ever bare. */
  icon?: Component
  /** Colour family of the tile and the hint dot. */
  tone?: `${UiTone}`
  /** Line under the figure. */
  hint?: string
  /** Whether the hint carries a breathing dot (the figure needs the reader). */
  pulse?: boolean
  /** Shows a placeholder instead of the figure. */
  loading?: boolean
  /** `data-testid` of the tile; the figure gets the `-value` suffix. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  format: undefined,
  icon: undefined,
  tone: UiTone.Primary,
  hint: undefined,
  pulse: false,
  loading: false,
  testid: undefined,
})

/** How long one count runs, in milliseconds. */
const COUNT_DURATION_MS = 900

/** The media query of a reader who asked for less motion. */
const REDUCED_MOTION_QUERY = '(prefers-reduced-motion: reduce)'

/** Frame of the tile: frosted glass over the hero, lifting a little on hover. */
const FRAME_CLASSES = [
  'group relative overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface/80 p-3 backdrop-blur-md sm:p-4 shadow-[var(--rd-shadow-1)]',
  'transition duration-base ease-[var(--rd-ease)] hover:-translate-y-0.5 hover:shadow-[var(--rd-shadow-2)]',
].join(' ')

/** The tile's root, observed to start the count when it comes into view. */
const root = ref<HTMLElement | null>(null)

/** The number drawn while a count runs; null shows the final value. */
const running = ref<number | null>(null)

/** The pending animation frame, or 0. */
let frame = 0

/** Watches the tile come into view; null where the browser has no observer. */
let observer: IntersectionObserver | null = null

/** Whether the tile has been seen on screen. */
const seen = ref(false)

/** Class list of the icon tile in the tone's tint. */
const tileClasses = computed(() => `grid size-8 shrink-0 sm:size-11 place-items-center rounded-[var(--rd-r-sm)] ${ICON_TONE_CLASSES[props.tone as UiTone]}`)

/** The text shown: the running count while one runs, the final value otherwise, through the formatter when given. */
const shown = computed(() => {
  const number = running.value ?? props.value
  return props.format ? props.format(number) : String(Math.round(number))
})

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
  if (!Number.isFinite(to) || from === to || window.matchMedia?.(REDUCED_MOTION_QUERY).matches) {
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
    const progress = Math.min(1, (now - began) / COUNT_DURATION_MS)
    const eased = 1 - Math.pow(1 - progress, 3)
    const value = from + (to - from) * eased
    // Whole figures count in whole steps; amounts keep their cents while they run.
    running.value = Number.isInteger(to) ? Math.round(value) : value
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
  if (!root.value || typeof IntersectionObserver === 'undefined') {
    return
  }
  observer = new IntersectionObserver((entries) => {
    if (entries.some(entry => entry.isIntersecting)) {
      seen.value = true
      observer?.disconnect()
      observer = null
    }
  })
  observer.observe(root.value)
})

onUnmounted(() => {
  observer?.disconnect()
  observer = null
  stop()
})

// The first count starts once the tile was seen and its figure is in, whichever comes last.
watch([seen, () => props.loading], ([isSeen, isLoading], [wasSeen, wasLoading]) => {
  if (isSeen && !isLoading && (!wasSeen || wasLoading)) {
    run(0)
  }
})

// A later change counts from the old figure to the new one.
watch(() => props.value, (next, previous) => {
  if (seen.value && !props.loading) {
    run(previous)
  }
})
</script>
