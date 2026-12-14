<template>
  <th :data-actions="actions || undefined" :class="[padding, 'text-xs font-semibold text-rd-faint uppercase tracking-normal sm:tracking-wider', alignClass]">
    <slot>{{ actions ? $t('common.actions') : '' }}</slot>
  </th>
</template>

<script setup lang="ts">
/**
 * TableTh (`UiTableTh`). A header cell: small uppercase muted text, left-aligned by default. `actions` heads the row
 * actions column: right aligned and captioned "Actions" by default, so no table has a nameless actions column.
 */
import { computed, inject, ref } from 'vue'
import { UiAlign, UiTableDensity } from '~/utils/ui/enums'
import { TABLE_DENSITY_KEY, tableCellPadding } from '~/utils/ui/tableDensity'

/** Props of TableTh. */
interface Props {
  /** Text alignment; defaults to left. */
  align?: `${UiAlign}`
  /** Heads the row actions column: right aligned, with the shared "Actions" caption when the slot is empty. */
  actions?: boolean
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  align: undefined,
  actions: false,
})

/** Spacing of the table the cell sits in; the standard one outside a UiTable. */
const density = inject(TABLE_DENSITY_KEY, ref(UiTableDensity.Default))

/** Padding utilities for the table's density. */
const padding = computed(() => tableCellPadding(density.value))

/** Alignment utility for the chosen `align`. */
const alignClass = computed(() => {
  if (props.actions) {
    return 'text-right'
  }
  if (props.align === UiAlign.Center) {
    return 'text-center'
  }
  if (props.align === UiAlign.Right) {
    return 'text-right'
  }
  return 'text-left'
})
</script>
