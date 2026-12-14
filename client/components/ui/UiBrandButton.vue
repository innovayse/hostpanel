<template>
  <button
    :type="type"
    :disabled="disabled || loading"
    :aria-busy="loading || undefined"
    :class="classes"
  >
    <Loader2 v-if="loading" :size="16" :stroke-width="2" class="animate-spin" aria-hidden="true" />
    <slot />
  </button>
</template>

<script setup lang="ts">
/**
 * UiBrandButton: the one decisive action of a workspace (publish, launch), on the brand gradient with its contrast text and
 * the soft primary glow, lifting a little on hover with the spring motion. A screen has at most one. While `loading` it is
 * disabled, marked `aria-busy` and shows a spinner beside its label. `@click` and the test id fall through to the button.
 */
import { computed } from 'vue'
import { Loader2 } from 'lucide-vue-next'
import { UiButtonType } from '~/utils/ui/enums'
import { FOCUS_RING_OFFSET } from '~/utils/ui/tones'

/** Props of UiBrandButton. */
interface Props {
  /** Native button type. */
  type?: `${UiButtonType}`
  /** Disables the button. */
  disabled?: boolean
  /** Shows a spinner and disables the button. */
  loading?: boolean
}

withDefaults(defineProps<Props>(), {
  type: UiButtonType.Button,
  disabled: false,
  loading: false,
})

/** Class list of the button. */
const classes = computed(() => [
  'inline-flex min-h-11 sm:min-h-9 max-w-full items-center justify-center gap-2 whitespace-nowrap rounded-control bg-gradient-brand px-4 text-sm font-semibold text-on-brand shadow-glow-primary',
  'transition duration-base ease-spring hover:-translate-y-px hover:brightness-110 active:translate-y-0',
  'disabled:cursor-not-allowed disabled:opacity-60 disabled:hover:translate-y-0',
  FOCUS_RING_OFFSET,
  'ring-offset-rd-surface',
].join(' '))
</script>
