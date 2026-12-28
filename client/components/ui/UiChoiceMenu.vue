<template>
  <UiPopover v-model="open" panel-class="w-48">
    <template #trigger="{ toggle }">
      <button
        type="button"
        :aria-label="`${label}: ${chosen?.label ?? ''}`"
        :title="chosen?.label"
        aria-haspopup="menu"
        :aria-expanded="open"
        :data-testid="testid"
        :class="TRIGGER_CLASSES"
        @click="toggle"
      >
        <component :is="chosen.icon" v-if="chosen?.icon" :size="18" :stroke-width="2" aria-hidden="true" />
        <span v-if="showLabel" class="min-w-0 truncate text-sm font-semibold text-rd-text">{{ chosen?.label }}</span>
        <ChevronDown :size="14" :stroke-width="2" :class="['shrink-0 transition-transform duration-200', open ? 'rotate-180' : '']" aria-hidden="true" />
      </button>
    </template>
    <button
      v-for="option in options"
      :key="option.value"
      type="button"
      role="menuitemradio"
      :aria-checked="option.value === modelValue"
      :data-testid="option.testid"
      :class="[ROW_CLASSES, option.value === modelValue ? 'bg-rd-accent-soft font-semibold text-rd-accent' : 'text-rd-muted hover:bg-rd-surface-2 hover:text-rd-text']"
      @click="choose(option.value)"
    >
      <component :is="option.icon" v-if="option.icon" :size="16" :stroke-width="2" class="shrink-0" aria-hidden="true" />
      <span class="min-w-0 flex-1 truncate">{{ option.label }}</span>
      <Check v-if="option.value === modelValue" :size="16" :stroke-width="2" class="shrink-0" aria-hidden="true" />
    </button>
  </UiPopover>
</template>

<script setup lang="ts" generic="T extends string">
/**
 * UiChoiceMenu: a single choice between a few options for a toolbar without room for a segmented control. The trigger
 * shows the chosen option's icon, its name when asked to, and a chevron; the menu names every option and checks the chosen one. The trigger's
 * accessible name says what is being chosen and what is chosen now.
 */
import { computed, ref } from 'vue'
import type { Component } from 'vue'
import { Check, ChevronDown } from 'lucide-vue-next'
import { FOCUS_RING } from '~/utils/ui/tones'

/** One option of the menu. */
interface Choice {
  /** The value emitted when it is chosen. */
  value: T
  /** Its name. */
  label: string
  /** Its lucide icon, which also stands on the trigger while it is chosen; a menu without icons shows its label there. */
  icon?: Component
  /** `data-testid` of its row. */
  testid?: string
}

/** Props of UiChoiceMenu. */
interface Props {
  /** The options, in menu order. */
  options: readonly Choice[]
  /** The chosen value (v-model). */
  modelValue: T
  /** What is being chosen, for the trigger's accessible name. */
  label: string
  /** Whether the trigger also writes the chosen option's name. */
  showLabel?: boolean
  /** `data-testid` of the trigger. */
  testid?: string
}

/** Props with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  showLabel: false,
  testid: undefined,
})

/** Events the menu emits. */
const emit = defineEmits<{
  /** The reader chose another option. */
  'update:modelValue': [value: T]
}>()

/** The trigger: as tall as the medium icon button beside it, and as wide as the menu, which a toolbar may stretch; a long name is cut. */
const TRIGGER_CLASSES = `inline-flex h-11 w-full items-center justify-between gap-1.5 rounded-[var(--rd-r)] border border-rd-line bg-rd-surface-2 px-3 text-rd-muted transition duration-200 ease-[var(--rd-ease)] hover:border-rd-accent-edge hover:text-rd-text sm:h-9 sm:px-2.5 ${FOCUS_RING}`

/** One row of the menu, without its colours. */
const ROW_CLASSES = `flex min-h-11 w-full items-center gap-2.5 rounded-[var(--rd-r)] px-3 py-2 text-left text-sm transition-colors duration-200 sm:min-h-9 ${FOCUS_RING}`

/** Whether the menu is open. */
const open = ref(false)

/** The chosen option. */
const chosen = computed(() => props.options.find(option => option.value === props.modelValue))

/**
 * Closes the menu and emits the chosen value; choosing the current one emits nothing.
 *
 * @param value - The option's value.
 * @returns Nothing.
 */
const choose = (value: T): void => {
  open.value = false
  if (value !== props.modelValue) {
    emit('update:modelValue', value)
  }
}
</script>
