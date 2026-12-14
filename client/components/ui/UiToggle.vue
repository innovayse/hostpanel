<template>
  <button
    type="button"
    role="switch"
    :aria-checked="modelValue"
    :aria-label="label"
    :disabled="disabled || loading"
    :data-testid="testid"
    :class="trackClasses"
    @click="emit('update:modelValue', !modelValue)"
  >
    <Loader2 v-if="loading" :size="14" :class="['absolute top-0.5 left-0.5 w-5 h-5 animate-spin', modelValue ? 'text-on-brand' : 'text-rd-text']" />
    <span
      v-else
      :class="['absolute top-0.5 left-0.5 w-5 h-5 rounded-full transition-transform duration-300 ease-[var(--rd-ease)] shadow-[var(--rd-shadow-1)]', modelValue ? 'translate-x-6 bg-on-brand' : 'translate-x-0 bg-rd-surface']"
    />
  </button>
</template>

<script setup lang="ts">
/**
 * UiToggle: an on/off switch.
 *
 * It never flips itself: a click emits the value the reader asked for and the parent decides
 * whether to accept it, so a refused request leaves the switch where it was. While `loading` it
 * shows a spinner in place of the knob and ignores clicks.
 */
import { computed } from 'vue'
import { Loader2 } from 'lucide-vue-next'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiToggle. */
interface Props {
  /** Whether the switch is on (v-model). */
  modelValue: boolean
  /** Accessible name of the switch (what it turns on or off). */
  label: string
  /** Shows a spinner and ignores clicks. */
  loading?: boolean
  /** Disables the switch. */
  disabled?: boolean
  /** `data-testid` of the switch. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  loading: false,
  disabled: false,
  testid: undefined,
})

/** Events the toggle emits. */
const emit = defineEmits<{
  /** The reader asked for the opposite state. */
  'update:modelValue': [value: boolean]
}>()

/** Class list of the track (its `before` pseudo-element widens the touch area to 44px without changing the drawn size): the rd accent when on; a clearly bordered quiet fill when off so it reads on a white and on a dark page. */
const trackClasses = computed(() => [
  'ui-toggle relative w-12 h-6 before:absolute before:inset-x-0 before:-inset-y-2.5 rounded-full border transition-all duration-300 ease-[var(--rd-ease)] flex-shrink-0 disabled:cursor-not-allowed disabled:opacity-70',
  FOCUS_RING,
  props.modelValue
    ? 'ui-toggle-on bg-rd-accent border-rd-accent'
    : 'bg-rd-surface-3 border-rd-line-strong hover:border-rd-accent-edge',
].join(' '))
</script>
