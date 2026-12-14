<template>
  <NuxtLink :to="to" :data-testid="testid" :class="classes">
    <slot />
  </NuxtLink>
</template>

<script setup lang="ts">
/**
 * UiLinkCard: a whole card that is one link (a row of a list that opens its detail page).
 *
 * The root carries the `group` class, so content inside can react to hovering the card with
 * `group-hover:` utilities.
 */
import { computed } from 'vue'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiLinkCard. */
interface Props {
  /** In-app route the card opens. */
  to: string
  /** Draws the frame in the accent colour (an entry that still needs an action). */
  highlight?: boolean
  /** `data-testid` of the card. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  highlight: false,
  testid: undefined,
})

/** Class list of the card. */
const classes = computed(() => [
  'group block p-5 rounded-[var(--rd-r-lg)] bg-rd-surface border shadow-[var(--rd-shadow-1)] transition-all duration-200 ease-[var(--rd-ease)] hover:shadow-[var(--rd-shadow-2)]',
  FOCUS_RING,
  props.highlight
    ? 'border-rd-info/30 hover:border-rd-info/50'
    : 'border-rd-line hover:border-rd-accent-edge',
].join(' '))
</script>
