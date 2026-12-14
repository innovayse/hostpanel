<template>
  <div class="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mt-4">
    <div class="flex items-center gap-2 text-sm text-rd-faint">
      <span>{{ $t('ui.pagination.show') }}</span>
      <div class="w-24">
        <UiSelect
          :model-value="perPage"
          :options="sizeOptions"
          :placeholder="String(perPage)"
          size="sm"
          testid="ui-pagination-size"
          @update:model-value="changePerPage(Number($event))"
        />
      </div>
      <span>{{ $t('ui.pagination.entries') }}</span>
    </div>

    <nav class="flex flex-wrap items-center gap-1" :aria-label="$t('ui.pagination.label')">
      <button
        type="button"
        data-testid="ui-pagination-prev"
        class="min-h-11 px-3 py-1.5 sm:min-h-8"
        :class="[NAV_BASE, modelValue <= 1
          ? NAV_DISABLED
          : NAV_ENABLED]"
        :disabled="modelValue <= 1"
        @click="emit('update:modelValue', modelValue - 1)"
      >{{ $t('ui.pagination.prev') }}</button>

      <button
        v-for="p in pageRange"
        :key="p"
        type="button"
        :data-testid="`ui-pagination-page-${p}`"
        :aria-current="p === modelValue ? 'page' : undefined"
        class="h-11 w-11 sm:h-8 sm:w-8"
        :class="[NAV_BASE, p === modelValue ? PAGE_CURRENT : NAV_ENABLED]"
        @click="emit('update:modelValue', p)"
      >{{ p }}</button>

      <button
        type="button"
        data-testid="ui-pagination-next"
        class="min-h-11 px-3 py-1.5 sm:min-h-8"
        :class="[NAV_BASE, modelValue >= totalPages
          ? NAV_DISABLED
          : NAV_ENABLED]"
        :disabled="modelValue >= totalPages"
        @click="emit('update:modelValue', modelValue + 1)"
      >{{ $t('ui.pagination.next') }}</button>
    </nav>
  </div>
</template>

<script setup lang="ts">
/**
 * UiPagination: page buttons (a window of five around the current page) plus a page-size select.
 *
 * Changing the size emits the new size and resets the page to 1 so the reader never lands past
 * the end of the shorter list.
 */
import { computed } from 'vue'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiPagination. */
interface Props {
  /** Current page, 1-based (v-model). */
  modelValue: number
  /** Number of pages. */
  totalPages: number
  /** Rows per page (v-model:per-page). */
  perPage: number
  /** Page sizes offered in the select. */
  pageSizes?: number[]
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  pageSizes: () => [10, 25, 50],
})

/** Emits the component raises. */
const emit = defineEmits<{
  /** The reader moved to another page. */
  'update:modelValue': [page: number]
  /** The reader chose another page size. */
  'update:perPage': [size: number]
}>()

/** Frame shared by the prev, next and page buttons: shape, surface, transition and focus ring. */
const NAV_BASE = `rounded-[var(--rd-r)] border text-sm transition-all ease-[var(--rd-ease)] bg-rd-surface ${FOCUS_RING}`

/** Look of an enabled, non-current button. */
const NAV_ENABLED = 'border-rd-line text-rd-muted hover:border-rd-accent-edge hover:bg-rd-surface-2 hover:text-rd-text'

/** Look of a disabled prev/next button: dimmed but still readable. */
const NAV_DISABLED = 'border-rd-line text-rd-faint opacity-60 cursor-not-allowed'

/** Look of the current page: solid rd accent with white text, in both themes. */
const PAGE_CURRENT = 'bg-rd-accent border-rd-accent text-on-brand font-semibold shadow-[var(--rd-shadow-1)] hover:bg-rd-accent-ink'

/** Options of the page-size select. */
const sizeOptions = computed(() => props.pageSizes.map((size) => ({ value: size, label: String(size) })))

/** Pages shown as buttons: two either side of the current one. */
const pageRange = computed(() => {
  const delta = 2
  const pages: number[] = []
  for (let page = Math.max(1, props.modelValue - delta); page <= Math.min(props.totalPages, props.modelValue + delta); page++) {
    pages.push(page)
  }
  return pages
})

/**
 * Emits the new page size and returns to page 1.
 *
 * @param size The chosen page size.
 */
const changePerPage = (size: number): void => {
  emit('update:perPage', size)
  emit('update:modelValue', 1)
}
</script>
