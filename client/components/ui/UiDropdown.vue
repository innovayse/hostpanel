<template>
  <div ref="wrapperRef" class="relative w-full min-w-0">
    <label v-if="label" class="block text-sm font-medium text-rd-text mb-2">
      {{ label }}
      <span v-if="required" class="text-rd-accent">*</span>
    </label>

    <!-- Trigger -->
    <button
      :id="id"
      type="button"
      :disabled="disabled"
      :class="triggerClasses"
      :aria-haspopup="'listbox'"
      :aria-expanded="isOpen"
      :data-testid="testid"
      @click="toggleDropdown"
    >
      <Icon
        v-if="icon"
        :name="icon"
        class="absolute left-3 top-1/2 -translate-y-1/2 text-rd-faint"
      />

      <span v-if="selectedOption" class="block truncate text-left">
        {{ selectedOption.label }}
      </span>
      <span v-else class="block truncate text-left text-rd-faint">
        {{ placeholder ?? $t('ui.selectPlaceholder') }}
      </span>

      <ChevronDown
        :size="20"
        :stroke-width="2"
        class="absolute right-3 top-1/2 -translate-y-1/2 text-rd-faint transition-transform duration-200"
        :class="{ 'rotate-180': isOpen }"
      />
    </button>

    <p v-if="error" class="mt-2 text-sm text-rd-bad">
      {{ error }}
    </p>
    <p v-else-if="hint" class="mt-2 text-sm text-rd-faint">
      {{ hint }}
    </p>

    <!-- Menu -->
    <UiSheetPanel
      :open="isOpen"
      :lazy="false"
      :transition="MENU_TRANSITION"
      anchored-class="absolute z-50 mt-2 w-full rounded-[var(--rd-r-lg)] bg-rd-surface border border-rd-line shadow-[var(--rd-shadow-3)] overflow-hidden"
      @close="closeDropdown"
    >
      <div>
        <div class="max-h-60 overflow-y-auto max-sm:max-h-none [&::-webkit-scrollbar]:w-2 [&::-webkit-scrollbar-track]:rounded [&::-webkit-scrollbar-track]:bg-rd-surface-2 [&::-webkit-scrollbar-thumb]:rounded [&::-webkit-scrollbar-thumb]:bg-rd-line-strong">
          <button
            v-for="option in options"
            :key="option.value"
            type="button"
            :data-testid="`ui-dropdown-option-${option.value}`"
            :class="[
              'w-full px-4 py-3 text-left text-sm transition-all duration-200 flex items-center justify-between group focus:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-rd-accent/40',
              modelValue === option.value
                ? 'bg-rd-accent-soft text-rd-accent font-semibold'
                : 'text-rd-muted hover:bg-rd-surface-2 hover:text-rd-text'
            ]"
            @click="selectOption(option)"
          >
            <span>{{ option.label }}</span>
            <Check
              v-if="modelValue === option.value"
              :size="18"
              :stroke-width="2"
            />
          </button>
        </div>
      </div>
    </UiSheetPanel>
  </div>
</template>

<script setup lang="ts">
/**
 * UiDropdown: a bordered single-choice dropdown (the "heavy" sibling of UiSelect).
 *
 * Same value contract as UiSelect; differs in look (own size scale, accent-tinted selected row) and in
 * keeping its menu mounted (`v-show`) so a long list does not re-render on every open.
 */
import { computed, ref } from 'vue'
import { ChevronDown, Check } from 'lucide-vue-next'
import { onClickOutside } from '@vueuse/core'
import { UiSize } from '~/utils/ui/enums'
import { CONTROL_SIZE_CLASSES } from '~/utils/ui/tones'

/** Drop-in of the menu under the trigger from `sm` up (a phone gets the bottom sheet's slide). */
const MENU_TRANSITION = {
  enterActiveClass: 'transition-all duration-200 ease-out',
  enterFromClass: 'opacity-0 -translate-y-2.5',
  leaveActiveClass: 'transition-all duration-200 ease-in',
  leaveToClass: 'opacity-0 -translate-y-1',
}

/** One choice of the menu. */
interface DropdownOption {
  /** Text shown to the reader. */
  label: string
  /** Value emitted when chosen. */
  value: string | number
}

/** Props of UiDropdown. */
interface Props {
  /** DOM id of the trigger. */
  id?: string
  /** Label text above the trigger. */
  label?: string
  /** Selected value (v-model). */
  modelValue?: string | number
  /** Text shown while nothing is selected. */
  placeholder?: string
  /** The choices. */
  options: DropdownOption[]
  /** Marks the field required and adds the asterisk. */
  required?: boolean
  /** Disables the dropdown. */
  disabled?: boolean
  /** Error line; also switches to the error look. */
  error?: string
  /** Neutral help line, hidden while an error shows. */
  hint?: string
  /** Name of a leading icon (Nuxt Icon). */
  icon?: string
  /** Size step. */
  size?: `${UiSize}`
  /** `data-testid` of the trigger button. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  id: undefined,
  label: undefined,
  modelValue: undefined,
  placeholder: undefined,
  required: false,
  disabled: false,
  error: undefined,
  hint: undefined,
  icon: undefined,
  size: UiSize.Md,
  testid: undefined,
})

/** Emits the component raises. */
const emit = defineEmits<{
  /** The reader picked an option. */
  'update:modelValue': [value: string | number]
}>()

/** Whether the menu is showing. */
const isOpen = ref(false)

/** The wrapper, used to detect clicks outside. */
const wrapperRef = ref<HTMLElement | null>(null)

/** The option matching the current value. */
const selectedOption = computed(() => props.options.find((option) => option.value === props.modelValue))

/** Opens or closes the menu unless disabled. */
const toggleDropdown = (): void => {
  if (!props.disabled) {
    isOpen.value = !isOpen.value
  }
}

/** Closes the menu. */
const closeDropdown = (): void => {
  isOpen.value = false
}

/**
 * Emits the chosen option and closes the menu.
 *
 * @param option The option the reader picked.
 */
const selectOption = (option: DropdownOption): void => {
  emit('update:modelValue', option.value)
  closeDropdown()
}

// A click inside the phone bottom sheet (moved to <body>) is not outside the dropdown.
onClickOutside(wrapperRef, closeDropdown, { ignore: ['[data-ui-sheet]'] })

/** Class list of the trigger button. */
const triggerClasses = computed(() => {
  let state: string
  if (props.error) {
    state = 'border-rd-bad/60 focus-visible:border-rd-bad focus-visible:ring-rd-bad/40 bg-rd-bad/12'
  } else if (isOpen.value) {
    state = 'border-rd-accent-edge ring-2 ring-rd-accent/40 bg-rd-surface-2'
  } else {
    state = 'border-rd-line focus-visible:border-rd-accent-edge focus-visible:ring-rd-accent/40 bg-rd-surface-2 hover:border-rd-line-strong'
  }
  return [
    'relative w-full border rounded-[var(--rd-r)] transition-all duration-200 ease-[var(--rd-ease)] focus:outline-none focus-visible:ring-2 text-rd-text text-left pr-10',
    CONTROL_SIZE_CLASSES[props.size as UiSize],
    props.icon ? 'pl-10' : '',
    state,
    props.disabled ? 'bg-rd-surface-2 cursor-not-allowed opacity-60' : 'cursor-pointer',
  ].filter(Boolean).join(' ')
})
</script>
