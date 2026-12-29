<template>
  <div class="flex min-h-11 items-baseline gap-3 sm:min-h-0" :class="disabled ? 'opacity-60' : ''">
    <!-- The wrapper is positioned so the visually hidden input sits on its box: focusing it scrolls to the right place.
         The zero-width character gives it the baseline of a line of the label's text, so the row sets the box level with
         the first line whatever the padding or height of that line. -->
    <span class="relative flex flex-shrink-0 items-center text-sm leading-relaxed before:content-['\200b']">
      <input
        :id="inputId"
        type="checkbox"
        :checked="modelValue"
        :disabled="disabled"
        :required="required"
        :aria-describedby="descriptionId"
        :data-testid="testid ? `${testid}-input` : undefined"
        class="peer sr-only"
        @change="handleChange"
      >
      <!-- Decoration only: the native input above is the one control. A pointer click here toggles the value. -->
      <span
        aria-hidden="true"
        :data-testid="testid"
        class="ui-check relative before:absolute before:-inset-3 w-5 h-5 rounded-[var(--rd-r-sm)] border-2 transition-all duration-150 ease-[var(--rd-ease)] flex items-center justify-center"
        :class="[
          PEER_FOCUS_RING,
          modelValue
            ? 'ui-check-on bg-rd-accent border-rd-accent'
            : 'bg-rd-surface-2 border-rd-line-strong hover:border-rd-accent-edge',
          disabled ? 'cursor-not-allowed' : 'cursor-pointer',
        ]"
        @click="toggle"
      >
        <Check v-if="modelValue" class="w-3 h-3 text-on-brand" :stroke-width="3" aria-hidden="true" />
      </span>
    </span>
    <div v-if="label || $slots.default" class="flex-1 text-sm leading-relaxed">
      <label
        :for="inputId"
        class="block py-3 font-medium text-rd-muted transition-colors sm:py-0"
        :class="disabled ? 'cursor-not-allowed' : 'cursor-pointer hover:text-rd-text'"
        @click.prevent="toggle"
      >
        {{ label }}
        <slot />
      </label>
      <p v-if="description" :id="descriptionId" class="text-rd-faint text-xs mt-1">{{ description }}</p>
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiCheckbox: a themed checkbox with an optional label and description.
 *
 * The visually hidden native checkbox is the only control: it takes keyboard focus and carries the
 * name, state and form semantics. The box drawn beside it is `aria-hidden` decoration. Both the box
 * and the label toggle the value.
 */
import { Check } from 'lucide-vue-next'
import { computed, useId } from 'vue'
import { PEER_FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiCheckbox. */
interface Props {
  /** DOM id of the native checkbox; generated when omitted. */
  id?: string
  /** Label text next to the box. */
  label?: string
  /** Muted helper text under the label. */
  description?: string
  /** Checked state (v-model). */
  modelValue?: boolean
  /** Disables the checkbox. */
  disabled?: boolean
  /** Marks the native checkbox required. */
  required?: boolean
  /** `data-testid` of the visible box; the native input gets it suffixed with `-input`. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  id: undefined,
  label: undefined,
  description: undefined,
  modelValue: false,
  disabled: false,
  required: false,
  testid: undefined,
})

/** Emits the component raises. */
const emit = defineEmits<{
  /** The checked state changed. */
  'update:modelValue': [value: boolean]
}>()

/** Generated id used when the caller passes none. */
const generatedId = useId()

/** The id bound to the native checkbox and the label. */
const inputId = computed(() => props.id ?? generatedId)

/** Id of the description when there is one; the native input is described by it, so the agreement text is read with the control. */
const descriptionId = computed((): string | undefined => (props.description ? `${inputId.value}-description` : undefined))

/** Flips the value unless disabled. */
const toggle = (): void => {
  if (!props.disabled) {
    emit('update:modelValue', !props.modelValue)
  }
}

/**
 * Forwards a change of the native checkbox (form autofill, assistive tech).
 *
 * @param event The native change event.
 */
const handleChange = (event: Event): void => {
  emit('update:modelValue', (event.target as HTMLInputElement).checked)
}
</script>
