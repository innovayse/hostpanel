<template>
  <UiStack gap="sm" class="plugin-table" data-testid="plugin-table">
    <UiStack v-if="block.title" direction="row" gap="sm" align="center">
      <UiHeading :level="3" size="subsection">{{ block.title }}</UiHeading>
      <UiBlock v-if="!loading && !error && rows.length" as="span" class="inline-flex h-5 min-w-5 items-center justify-center rounded-pill bg-rd-accent/10 px-1.5 text-xs font-semibold tabular-nums text-rd-accent" data-testid="plugin-table-count">{{ rows.length }}</UiBlock>
    </UiStack>
    <UiAlert v-if="!loading && error" :variant="UiAlertVariant.Error" :live="false">
      <UiText :as="UiTextTag.Span" size="sm" data-testid="plugin-table-error">{{ error }}</UiText>
    </UiAlert>
    <!-- Cards are awaited as cards: a ghost table would flash up, wider than the pane, before they come. -->
    <UiStack v-else-if="loadingCards" gap="sm" aria-hidden="true" data-testid="plugin-table-cards-loading">
      <UiSkeleton v-for="ghost in GHOST_CARDS" :key="ghost" shape="block" class="h-14 rounded-[var(--rd-r-lg)]" />
    </UiStack>
    <UiStack v-else-if="showCards" gap="sm" data-testid="plugin-table-cards">
      <UiCard v-for="row in visibleRows" :key="row.key" padding="sm" class="plugin-table-card transition duration-base ease-out hover:-translate-y-0.5 hover:border-rd-accent/40 hover:shadow-[var(--rd-shadow-2)]" data-testid="plugin-table-card">
        <UiStack direction="row" gap="sm" align="center" wrap>
          <template v-for="cell in row.cells" :key="cell.key">
            <UiBadge v-if="cell.badge" size="sm">{{ cell.text }}</UiBadge>
            <UiText v-else-if="cell.first" :as="UiTextTag.Span" size="sm" weight="semibold" class="font-mono">{{ cell.text }}</UiText>
            <UiText v-else :as="UiTextTag.Span" size="xs" tone="muted">{{ cell.text }}</UiText>
          </template>
        </UiStack>
      </UiCard>
      <UiPagination v-if="pageCount > 1" v-model="page" :total-pages="pageCount" :per-page="perPage" />
    </UiStack>
    <template v-else>
      <UiTable
        scrollable
        class="plugin-table-grid"
        :label="block.title"
        :columns="block.columns.length"
        :loading="loading"
        :empty="rows.length === 0"
        :empty-text="$t('plugins.tableEmpty')"
      >
        <template #head>
          <UiTableHead>
            <UiTableRow>
              <UiTableTh v-for="column in block.columns" :key="column.field">{{ column.label }}</UiTableTh>
            </UiTableRow>
          </UiTableHead>
        </template>
        <UiTableBody>
          <UiTableRow v-for="row in visibleRows" :key="row.key" :hoverable="Boolean(block.rowLink)" data-testid="plugin-table-row">
            <UiTableTd v-for="cell in row.cells" :key="cell.key">
              <UiButton
                v-if="block.rowLink && cell.first"
                variant="bare"
                data-testid="plugin-table-row-open"
                @click="openRow(row.data)"
              >
                {{ cell.text }}
              </UiButton>
              <UiBadge v-else-if="cell.badge" size="sm">{{ cell.text }}</UiBadge>
              <template v-else>{{ cell.text }}</template>
            </UiTableTd>
          </UiTableRow>
        </UiTableBody>
      </UiTable>
      <UiPagination v-if="pageCount > 1" v-model="page" :total-pages="pageCount" :per-page="perPage" />
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginTableBlock: rows read from a GET route, one column per declared field, each value formatted as text with
 * the host's formatters (never as markup), paged in the panel when the view sets `pageSize`. A row link opens a
 * page of the plugin, its parameters read from the row; the view checks the page and every parameter. `display: cards`
 * draws each row as a card, for a narrow pane where a table would scroll sideways.
 *
 * The title carries the number of rows as a small pill; rows and cards rise in one after another and lift under the
 * pointer; a failed read is an error notice with its sentence.
 */
import { usePluginSource, usePluginView } from '~/composables/usePluginView'
import type { PluginTableBlock } from '~/types/pluginblock'
import { PluginTableDisplay } from '~/types/plugintabledisplay'
import { PluginValueFormat } from '~/types/pluginvalueformat'
import { formatPluginValue, readPluginField } from '~/utils/plugins'
import { UiAlertVariant, UiTextTag } from '~/utils/ui/enums'

/** Props of PluginTableBlock. */
interface Props {
  /** The block. */
  block: PluginTableBlock
}

/** One cell as the table draws it. */
interface TableCell {
  /** Unique within the row: the column's field and place. */
  key: string
  /** The formatted value. */
  text: string
  /** Whether the column draws its value as a badge. */
  badge: boolean
  /** Whether it is the row's first cell, which carries the row link. */
  first: boolean
}

/** One row as the table draws it. */
interface TableRow {
  /** The row's `id` when it has one, else its place in the reply. */
  key: string
  /** The row as the route sent it, which a row link reads its parameters from. */
  data: unknown
  /** The cells, in column order. */
  cells: TableCell[]
}

/** The props. */
const props = defineProps<Props>()

/** The reader's locale. */
const { locale } = useI18n()
/** The view's context: navigation. */
const context = usePluginView()

/** The rows read. */
const { value, loading, error } = usePluginSource(() => props.block.source, () => props.block.id)

/** The page shown, from 1. */
const page = ref(1)

/** The rows, each with its cells already formatted; a reply that is not an array has no rows. */
const rows = computed<TableRow[]>(() => (Array.isArray(value.value) ? value.value : []).map((data: unknown, position: number) => {
  const id = readPluginField(data, 'id')
  return {
    key: typeof id === 'string' || typeof id === 'number' ? `id-${id}` : `row-${position}`,
    data,
    cells: props.block.columns.map((column, index) => ({
      key: `${column.field}-${index}`,
      text: formatPluginValue(readPluginField(data, column.field), column.format, locale.value),
      badge: column.format === PluginValueFormat.Badge,
      first: index === 0,
    })),
  }
}))

/** The ghost cards shown while the cards are read, as keys. */
const GHOST_CARDS: readonly number[] = [1, 2, 3]

/** Whether rows that will be cards are being read for the first time; a refresh keeps the rows on screen. */
const loadingCards = computed(() => props.block.display === PluginTableDisplay.Cards && loading.value && rows.value.length === 0)

/** Whether the rows are drawn as cards: the view asked for them and there are rows to draw; empty stays with the table. */
const showCards = computed(() => props.block.display === PluginTableDisplay.Cards && rows.value.length > 0)

/** Rows per page: the view's size, or every row on one page. */
const perPage = computed(() => (props.block.pageSize && props.block.pageSize > 0 ? props.block.pageSize : Math.max(rows.value.length, 1)))

/** How many pages there are. */
const pageCount = computed(() => Math.max(1, Math.ceil(rows.value.length / perPage.value)))

/** The rows of the page shown. */
const visibleRows = computed(() => rows.value.slice((page.value - 1) * perPage.value, page.value * perPage.value))

/**
 * Opens the page the row links to.
 *
 * @param row - The row as the route sent it.
 * @returns Nothing.
 */
const openRow = (row: unknown): void => {
  if (props.block.rowLink) {
    context.open(props.block.rowLink, row)
  }
}

// A refresh can return fewer rows; a page past the end would show an empty table with no way back.
watch(pageCount, (count) => {
  if (page.value > count) {
    page.value = count
  }
})
</script>

<style scoped>
.plugin-table-card,
.plugin-table-grid :deep(tbody tr) {
  animation: plugin-table-in 0.4s var(--ease-out) both;
}

.plugin-table-card:nth-child(2),
.plugin-table-grid :deep(tbody tr:nth-child(2)) {
  animation-delay: 40ms;
}

.plugin-table-card:nth-child(3),
.plugin-table-grid :deep(tbody tr:nth-child(3)) {
  animation-delay: 80ms;
}

.plugin-table-card:nth-child(4),
.plugin-table-grid :deep(tbody tr:nth-child(4)) {
  animation-delay: 120ms;
}

.plugin-table-card:nth-child(n + 5),
.plugin-table-grid :deep(tbody tr:nth-child(n + 5)) {
  animation-delay: 160ms;
}

@keyframes plugin-table-in {
  from {
    opacity: 0;
    transform: translateY(6px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-table-card,
  .plugin-table-grid :deep(tbody tr) {
    animation: none;
  }
}
</style>
