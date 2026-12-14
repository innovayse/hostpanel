<template>
  <form
    class="flex items-center gap-2 rounded-xl border border-on-brand/20 bg-on-brand/10 p-1.5 pl-3 backdrop-blur-md"
    :data-testid="testid"
    @submit.prevent="emit('submit', modelValue.trim())"
  >
    <component :is="icon" v-if="icon" :size="16" :stroke-width="2" class="shrink-0 text-on-brand/70" aria-hidden="true" />
    <input
      :value="modelValue"
      type="text"
      :placeholder="placeholder"
      :aria-label="label"
      class="h-11 min-w-0 flex-1 bg-transparent text-base sm:h-9 sm:text-sm text-on-brand outline-none placeholder:text-on-brand/55"
      :data-testid="testid ? `${testid}-input` : undefined"
      @input="emit('update:modelValue', ($event.target as HTMLInputElement).value)"
    >
    <button
      type="submit"
      class="inline-flex h-11 sm:h-9 shrink-0 items-center gap-1.5 rounded-lg bg-on-brand px-3 text-sm font-semibold text-rd-promo-bg transition hover:shadow-[0_10px_30px_-10px_rgb(255_255_255/0.6)] active:scale-[0.97]"
      :data-testid="testid ? `${testid}-submit` : undefined"
    >
      <Search :size="15" :stroke-width="2.2" aria-hidden="true" />
      {{ submitLabel }}
    </button>
  </form>
</template>

<script setup lang="ts">
/**
 * UiGlassSearch: a frosted search field with a white submit button, for a dark brand surface (a promo card, a hero on
 * a gradient). White text in both colour modes, since the surface under it is always dark. Emits `submit` with the
 * trimmed text.
 */
import type { Component } from 'vue'
import { Search } from 'lucide-vue-next'

/** Props of UiGlassSearch. */
interface Props {
  /** The text typed (v-model). */
  modelValue: string
  /** Accessible name of the field. */
  label: string
  /** Label of the submit button. */
  submitLabel: string
  /** Grey hint inside the field. */
  placeholder?: string
  /** Lucide icon in front of the field. */
  icon?: Component
  /** `data-testid` of the form; the field and button get `-input` / `-submit`. */
  testid?: string
}

withDefaults(defineProps<Props>(), {
  placeholder: '',
  icon: undefined,
  testid: undefined,
})

/** Events of UiGlassSearch. */
const emit = defineEmits<{
  /** The text changed. */
  'update:modelValue': [value: string]
  /** The search was submitted, with the trimmed text. */
  submit: [value: string]
}>()
</script>
