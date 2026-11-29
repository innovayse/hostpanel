<script setup lang="ts">
/**
 * Country picker: a searchable `UiSelect` over a fixed list of countries.
 *
 * The model is the ISO 3166 alpha-2 code. Names come from the geo atlas, the list every country picker shares.
 * A caller that deals with a fixed set of countries (the EU member states) passes it as `only`. A caller whose value may also be
 * "no country" passes `noneLabel`: the list then starts with that choice, whose value is the empty string, which is
 * different from null, the state of a form that has not asked the question yet.
 */
import { computed } from 'vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import { useGeoOptions } from '@/composables/useGeoOptions'

import { useI18n } from 'vue-i18n'

const { t } = useI18n()

/** Props for UiCountrySelect. */
const props = defineProps<{
  /** ISO code of the selected country; null while nothing is chosen yet (the placeholder shows). */
  modelValue: string | null
  /** Text shown while nothing is selected. */
  placeholder?: string
  /** ISO codes the picker is limited to; every country of the atlas when omitted. */
  only?: readonly string[]
  /** Label of a first choice that means no country (the model is then the empty string); no such choice when omitted. */
  noneLabel?: string
}>()

const emit = defineEmits<{
  /** Emitted with the ISO code of the country the user picks. */
  'update:modelValue': [value: string]
}>()

/** Country list of the geo atlas, the same source every other country picker reads. */
const { geoCountries } = useGeoOptions()

/** The countries as `UiSelect` options: value is the ISO code, label the country name; entries without either, or outside `only`, are left out. */
const countryOptions = computed(() => [
  ...(props.noneLabel === undefined ? [] : [{ value: '', label: props.noneLabel }]),
  ...geoCountries.flatMap(c =>
    c.iso2 && c.name && (!props.only || props.only.includes(String(c.iso2)))
      ? [{ value: String(c.iso2), label: c.name }]
      : [],
  ),
])

/** Two-way bridge between the prop and the inner select. */
const selectedValue = computed({
  /**
   * Reads the bound code.
   *
   * @returns The ISO code the parent holds.
   */
  get: () => props.modelValue,
  /**
   * Publishes the picked code.
   *
   * @param value - The ISO code picked in the select; null only echoes an unchosen model, no option carries it.
   */
  set: (value) => {
    if (value !== null) {
      emit('update:modelValue', value)
    }
  },
})
</script>

<template>
  <UiSelect
    v-model="selectedValue"
    :options="countryOptions"
    :placeholder="placeholder || t('ui.uiCountrySelect.selectCountry')"
    searchable
    wide
  />
</template>
