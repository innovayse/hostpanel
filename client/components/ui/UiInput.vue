<template>
  <div class="w-full min-w-0">
    <label v-if="label" :for="inputId" class="block text-sm font-medium text-rd-text mb-2">
      {{ label }}
      <span v-if="required" class="text-rd-accent">*</span>
    </label>

    <div class="relative">
      <!-- Prefix slot (e.g. search icon) -->
      <div v-if="$slots.prefix" class="absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none text-rd-faint">
        <slot name="prefix" />
      </div>

      <Icon
        v-else-if="icon"
        :name="icon"
        class="absolute left-3 top-1/2 -translate-y-1/2 text-rd-faint pointer-events-none"
      />

      <input
        :id="inputId"
        ref="field"
        :name="name"
        :type="resolvedType"
        :value="modelValue"
        :placeholder="placeholder"
        :required="required"
        :disabled="disabled"
        :autocomplete="autocomplete"
        :min="isNumber ? min : undefined"
        :max="isNumber ? max : undefined"
        :step="isNumber ? step : undefined"
        :inputmode="inputMode"
        :aria-invalid="error ? 'true' : undefined"
        :data-testid="testid"
        :class="inputClasses"
        @input="$emit('update:modelValue', ($event.target as HTMLInputElement).value)"
        @blur="$emit('blur')"
        @focus="$emit('focus')"
        @keydown="onKeydown"
        @wheel.passive="onWheel"
      >

      <button
        v-if="isPassword"
        type="button"
        tabindex="-1"
        :data-testid="testid ? `${testid}-toggle` : 'ui-input-toggle'"
        :aria-label="showPassword ? $t('ui.hidePassword') : $t('ui.showPassword')"
        :class="toggleClasses"
        @click="showPassword = !showPassword"
      >
        <Eye v-if="!showPassword" :size="18" :stroke-width="2" />
        <EyeOff v-else :size="18" :stroke-width="2" />
      </button>

      <div v-else-if="isNumber" class="absolute inset-y-1 right-1 flex items-stretch gap-0.5" data-testid="ui-input-steps">
        <button
          v-for="button in stepButtons"
          :key="button.direction"
          type="button"
          tabindex="-1"
          :disabled="button.disabled"
          :aria-label="button.label"
          :data-testid="testid ? `${testid}-${button.name}` : `ui-input-${button.name}`"
          :class="STEP_CLASSES"
          @click="stepBy(button.direction)"
        >
          <component :is="button.icon" :size="16" :stroke-width="2" aria-hidden="true" />
        </button>
      </div>

      <AlertCircle
        v-else-if="error"
        :size="20"
        :stroke-width="2"
        class="absolute right-3 top-1/2 -translate-y-1/2 text-rd-bad"
      />
    </div>

    <p v-if="error" class="mt-2 text-sm text-rd-bad">{{ error }}</p>
    <p v-else-if="hint" class="mt-2 text-sm text-rd-faint">{{ hint }}</p>
  </div>
</template>

<script setup lang="ts">
/**
 * UiInput: a labelled single-line text field with error and hint lines.
 *
 * Owns the field frame (via the shared `fieldStateClasses`), the password reveal toggle, the step
 * buttons of a number and the left icon/prefix. A number field hides the browser's own spinner, which
 * no theme can reach, stays inside `min` and `max` when stepped, takes no sign when `min` is not
 * negative, and does not change while the page is scrolled over it. `data-testid` placed on the component lands on the wrapper; `testid` lands on
 * the `<input>` itself, which is what a test types into.
 */
import { computed, ref, useId, useSlots } from 'vue'
import type { Component } from 'vue'
import { AlertCircle, Eye, EyeOff, Minus, Plus } from 'lucide-vue-next'
import { UiInputType, UiSize } from '~/utils/ui/enums'
import { StepDirection, stepValue } from '~/utils/ui/stepper'
import { CONTROL_SIZE_CLASSES, FOCUS_RING, fieldStateClasses } from '~/utils/ui/tones'

/** Props of UiInput. */
interface Props {
  /** DOM id; generated when omitted so the label is always bound. */
  id?: string
  /** Label text above the field. */
  label?: string
  /** Kind of text the field takes. */
  type?: `${UiInputType}`
  /** Current value (v-model). */
  modelValue?: string | number
  /** Hint shown inside the empty field; every text field must set one. */
  placeholder?: string
  /** Marks the field required and adds the asterisk. */
  required?: boolean
  /** Disables the field. */
  disabled?: boolean
  /** Error line; also switches the field to its error look. */
  error?: string
  /** Neutral help line under the field, hidden while an error shows. */
  hint?: string
  /** Name of a leading icon (Nuxt Icon). */
  icon?: string
  /** Size step. */
  size?: `${UiSize}`
  /** Browser autocomplete token. */
  autocomplete?: string
  /** Form field name, for a form that posts natively. */
  name?: string
  /** Lowest value of a number field. */
  min?: number
  /** Highest value of a number field. */
  max?: number
  /** How far one press of a number field's step buttons goes; also the precision it takes. */
  step?: number
  /** `data-testid` of the inner input element. */
  testid?: string
}

/** One step button of a number field. */
interface StepButton {
  /** Which way it goes. */
  direction: StepDirection
  /** Its part of the `data-testid`. */
  name: string
  /** The name a screen reader says. */
  label: string
  /** The icon. */
  icon: Component
  /** Whether the step would leave the range, or the field is disabled. */
  disabled: boolean
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  id: undefined,
  label: undefined,
  type: UiInputType.Text,
  modelValue: undefined,
  placeholder: undefined,
  required: false,
  disabled: false,
  error: undefined,
  hint: undefined,
  icon: undefined,
  size: UiSize.Md,
  autocomplete: undefined,
  name: undefined,
  min: undefined,
  max: undefined,
  step: 1,
  testid: undefined,
})

/** Emits the component raises. */
const emit = defineEmits<{
  /** The user changed the value. */
  'update:modelValue': [value: string]
  /** The field lost focus. */
  blur: []
  /** The field gained focus. */
  focus: []
}>()

/** Translates the names of the step buttons. */
const { t } = useI18n()

/** The slots this input was given, read below to decide whether the field needs left padding. */
const slots = useSlots()

/** Generated id used when the caller passes none. */
const generatedId = useId()

/** The id bound to both the label and the input. */
const inputId = computed(() => props.id ?? generatedId)

/** Whether a password field currently shows its text. */
const showPassword = ref(false)

/** Whether this is a password field (it gets the reveal toggle). */
const isPassword = computed(() => props.type === UiInputType.Password)

/** Whether this is a number field (it gets the step buttons). */
const isNumber = computed(() => props.type === UiInputType.Number)

/** The native input. */
const field = ref<HTMLInputElement | null>(null)

/** Whether a number field takes no negative value, so a sign typed into it is a slip. */
const unsigned = computed(() => props.min !== undefined && props.min >= 0)

/** The phone keyboard of a number field: digits only for whole numbers from zero up, since that keyboard has no sign or point. */
const inputMode = computed(() => (isNumber.value && unsigned.value && Number.isInteger(props.step) ? 'numeric' : undefined))

/**
 * The value one step away from the current one. An empty field counts from zero, or starts at its lowest value; a number
 * typed outside the range comes back to its nearest end.
 *
 * @param direction - Which way to go.
 * @returns The value, or `null` when the step would leave the range.
 */
const stepped = (direction: StepDirection): number | null => {
  const current = Number(props.modelValue ?? 0) || 0
  if (props.min !== undefined && current < props.min) {
    return direction === StepDirection.Up ? props.min : null
  }
  if (props.max !== undefined && current > props.max) {
    return direction === StepDirection.Down ? props.max : null
  }
  return stepValue(current, props.step, direction, props.min, props.max)
}

/** The step buttons, lower first. */
const stepButtons = computed<StepButton[]>(() => [
  { direction: StepDirection.Down, name: 'decrease', label: t('ui.decrease'), icon: Minus, disabled: props.disabled || stepped(StepDirection.Down) === null },
  { direction: StepDirection.Up, name: 'increase', label: t('ui.increase'), icon: Plus, disabled: props.disabled || stepped(StepDirection.Up) === null },
])

/**
 * Moves a number field by one step.
 *
 * @param direction - Which way to go.
 */
const stepBy = (direction: StepDirection): void => {
  const next = stepped(direction)
  if (next !== null) {
    emit('update:modelValue', String(next))
  }
}

/**
 * Keeps a sign or an exponent out of a number field that takes none.
 *
 * @param event - The key press.
 */
const onKeydown = (event: KeyboardEvent): void => {
  if (isNumber.value && unsigned.value && ['-', '+', 'e', 'E'].includes(event.key)) {
    event.preventDefault()
  }
}

/** Leaves a number field when the page is scrolled over it; the browser would change the number instead. */
const onWheel = (): void => {
  if (isNumber.value) {
    field.value?.blur()
  }
}

/** Class list of a step button: a finger wide on a phone, the kit focus ring. */
const STEP_CLASSES = `flex w-10 items-center justify-center rounded-[var(--rd-r-sm)] text-rd-muted transition-colors hover:bg-rd-surface-3 hover:text-rd-text disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-transparent sm:w-8 ${FOCUS_RING}`

/** Hides the browser's own spinner. */
const NO_SPINNER_CLASSES = '[appearance:textfield] [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none'

/** Native input type after applying the password reveal toggle. */
const resolvedType = computed(() =>
  isPassword.value && showPassword.value ? UiInputType.Text : props.type,
)

/** Class list of the password reveal button: muted icon, one hover step, the kit focus ring. */
const toggleClasses = `absolute right-0 top-1/2 flex h-11 w-11 -translate-y-1/2 items-center justify-center rounded-[var(--rd-r-sm)] text-rd-faint hover:text-rd-text transition-colors ${FOCUS_RING}`

/** Class list of the `<input>`. */
const inputClasses = computed(() => {
  // `slots.prefix`, not `$slots` in a prop: the template's `v-if="$slots.prefix"` is right, but
  // the script has to read the same slot through useSlots() or the padding silently disappears.
  const iconPadding = (props.icon || slots.prefix) ? 'pl-10' : ''
  const plainPadding = (isPassword.value || props.error) ? 'pr-11' : ''
  const rightPadding = isNumber.value ? `pr-24 tabular-nums sm:pr-20 ${NO_SPINNER_CLASSES}` : plainPadding
  return [
    fieldStateClasses({ error: Boolean(props.error), disabled: props.disabled }),
    'placeholder:text-rd-faint',
    CONTROL_SIZE_CLASSES[props.size as UiSize],
    iconPadding,
    rightPadding,
  ].filter(Boolean).join(' ')
})
</script>
