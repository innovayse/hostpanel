<template>
  <td :class="[padding, 'text-sm', alignClass]">
    <slot />
  </td>
</template>

<script setup lang="ts">
/**
 * TableTd (`UiTableTd`): a data cell with the padding of its table's `density`. Use the `class` attribute for
 * colour or weight overrides.
 */
import { computed, inject, ref } from 'vue'
import { UiAlign, UiTableDensity } from '~/utils/ui/enums'
import { TABLE_DENSITY_KEY, tableCellPadding } from '~/utils/ui/tableDensity'

/** Props of TableTd. */
interface Props {
  /** Text alignment; left when omitted, like the header. */
  align?: `${UiAlign}`
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  align: undefined,
})

/** Spacing of the table the cell sits in; the standard one outside a UiTable. */
const density = inject(TABLE_DENSITY_KEY, ref(UiTableDensity.Default))

/** Padding utilities for the table's density. */
const padding = computed(() => tableCellPadding(density.value))

/** Alignment utility for the chosen `align`. */
const alignClass = computed(() => {
  if (props.align === UiAlign.Center) {
    return 'text-center'
  }
  if (props.align === UiAlign.Right) {
    return 'text-right'
  }
  return 'text-left'
})
</script>
