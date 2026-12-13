<template>
  <component :is="as" ref="root" :class="classes" :style="delayStyle">
    <slot />
  </component>
</template>

<script setup lang="ts">
/**
 * UiScrollReveal: lets its content fade and rise into place the first time it scrolls into view, staggered by `step`.
 *
 * The server markup and a browser without an intersection observer show the content as is: the entrance is armed only
 * after mount, so nothing is ever hidden without script. Reduced motion is handled in CSS (`.rd-reveal` lands at once).
 * Unlike UiReveal (which plays on page draw), this one waits for the content to be seen, for long pages.
 */
import { computed, onMounted, onUnmounted, ref } from 'vue'
import type { ComponentPublicInstance } from 'vue'

/** Props of UiScrollReveal. */
interface Props {
  /** Place among its siblings; each step starts the entrance 60 ms later (capped at 12 steps). */
  step?: number
  /** Element or component the wrapper renders as. */
  as?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  step: 0,
  as: 'div',
})

/** Delay per step, in milliseconds. */
const STEP_MS = 60

/** Highest step honoured, so a long list never waits seconds for its tail. */
const MAX_STEP = 12

/** The wrapper, observed for entering the viewport. */
const root = ref<Element | ComponentPublicInstance | null>(null)

/** Whether the entrance is armed (the content starts hidden); false on the server and before mount. */
const armed = ref(false)

/** Whether the content has been seen and has risen into place. */
const shown = ref(false)

/** Watches the wrapper; null where the browser has none or once it was seen. */
let observer: IntersectionObserver | null = null

/** Class list: nothing until armed, then the hidden start and the landed end. */
const classes = computed(() => {
  if (!armed.value) {
    return ''
  }
  return shown.value ? 'rd-reveal is-in' : 'rd-reveal'
})

/** The stagger of this step as the `--rd-delay` custom property. */
const delayStyle = computed(() => ({ '--rd-delay': `${Math.min(MAX_STEP, Math.max(0, Math.round(props.step))) * STEP_MS}ms` }))

/**
 * Resolves the wrapper's DOM element, whether it rendered a tag or a component.
 *
 * @returns The element, or null before mount.
 */
const element = (): Element | null => {
  const value = root.value
  if (!value) {
    return null
  }
  return value instanceof Element ? value : (value.$el as Element | null)
}

onMounted(() => {
  const target = element()
  if (!target || typeof IntersectionObserver === 'undefined') {
    return
  }
  armed.value = true
  observer = new IntersectionObserver((entries) => {
    if (entries.some(entry => entry.isIntersecting)) {
      // One frame after arming, so the hidden start is painted and the transition has somewhere to come from.
      requestAnimationFrame(() => {
        shown.value = true
      })
      observer?.disconnect()
      observer = null
    }
  }, { threshold: 0.08 })
  observer.observe(target)
})

onUnmounted(() => {
  observer?.disconnect()
  observer = null
})
</script>
