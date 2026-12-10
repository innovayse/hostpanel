<template>
  <button type="button" :disabled="disabled" :class="classes">
    <slot />
  </button>
</template>

<script setup lang="ts">
/**
 * UiSuggestionChip: a ready-made prompt as a small pill button, offered above or inside a chat. The label is the default
 * slot. `@click` and the test id fall through to the button.
 */
import { computed } from 'vue'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiSuggestionChip. */
interface Props {
  /** Disables the chip, as while a reply streams. */
  disabled?: boolean
}

withDefaults(defineProps<Props>(), {
  disabled: false,
})

/** Class list of the chip. */
const classes = computed(() => [
  'inline-flex h-8 shrink-0 items-center gap-1.5 whitespace-nowrap rounded-pill border border-border bg-surface-card px-3 text-xs font-medium text-text-secondary',
  'transition duration-base ease-out hover:border-primary-500/50 hover:text-text-primary disabled:cursor-not-allowed disabled:opacity-50',
  FOCUS_RING,
].join(' '))
</script>
