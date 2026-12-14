<template>
  <div ref="rootEl" :class="['overflow-hidden', !flush && 'rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface shadow-[var(--rd-shadow-1)]', phoneCards && 'ui-table-cards', phoneCards && flush && 'ui-table-cards-flush']">
    <div
      :class="scrollable ? 'overflow-x-auto focus:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-rd-accent/40' : undefined"
      :tabindex="scrollable && label ? 0 : undefined"
      :role="scrollable && label ? 'region' : undefined"
      :aria-label="scrollable ? label : undefined"
    >
      <table :class="['w-full', wide && 'md:min-w-[1100px]']">
        <slot name="head" />

        <!-- Placeholder rows: one skeleton per column, drawn instead of the body while the rows are read. -->
        <UiTableBody v-if="loading" aria-busy="true" data-testid="ui-table-loading">
          <UiTableRow v-for="row in LOADING_ROWS" :key="row" :hoverable="false">
            <UiTableTd v-for="column in columns" :key="column">
              <UiSkeleton />
            </UiTableTd>
          </UiTableRow>
        </UiTableBody>

        <!-- Nothing to list: one full-width row carrying the kit empty state. -->
        <UiTableBody v-else-if="empty" data-testid="ui-table-empty">
          <UiTableRow :hoverable="false">
            <UiTableTd :colspan="columns">
              <UiEmptyState :title="emptyText ?? ''" :description="emptyDescription" :icon="emptyIcon">
                <template v-if="$slots.empty" #default>
                  <slot name="empty" />
                </template>
              </UiEmptyState>
            </UiTableTd>
          </UiTableRow>
        </UiTableBody>

        <slot v-else />
      </table>
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiTable: the framed table shell; compose it with TableHead, TableBody, TableRow, TableTh and
 * TableTd (`UiTableHead` and the rest). The frame clips the corners; `scrollable` lets wide tables scroll
 * sideways inside it; `flush` drops the frame for a table that sits inside a section or card of its own; `density` sets the cell spacing
 * and `wide` keeps a many-column table wide enough to scroll rather than squeeze.
 *
 * Put the header in the `head` slot and the body in the default slot. While `loading` the body is
 * replaced by placeholder rows, and when `empty` by one full-width row with the empty state, so a
 * screen never draws those states by hand. A table that needs neither can keep its header and body in the default slot.
 */
import { onBeforeUnmount, onMounted, provide, ref, toRef } from 'vue'
import type { Component } from 'vue'
import { UiTableCellPhone, UiTableDensity } from '~/utils/ui/enums'
import { TABLE_DENSITY_KEY } from '~/utils/ui/tableDensity'

/** How many placeholder rows the loading state draws. */
const LOADING_ROWS = 4

/** Props of UiTable. */
interface Props {
  /** Allows horizontal scrolling inside the frame. */
  scrollable?: boolean
  /**
   * Accessible name of the scroll area. When set on a scrollable table the area becomes a focus
   * stop, which is what lets a keyboard reader scroll a table wider than the screen.
   */
  label?: string
  /** Drops the frame (border, radius, background) for a table embedded in a section that frames it already. */
  flush?: boolean
  /** Replaces the body with placeholder rows while the data is read. Wins over `empty`. */
  loading?: boolean
  /** Replaces the body with the empty state; the screen sets it when there is no row to list. */
  empty?: boolean
  /** Headline of the empty state. */
  emptyText?: string
  /** Supporting sentence of the empty state. */
  emptyDescription?: string
  /** Lucide icon of the empty state. */
  emptyIcon?: Component
  /** Cell spacing; the cells read it, so a screen never restyles single cells. */
  density?: `${UiTableDensity}`
  /** Keeps a many-column table at a comfortable width from the medium breakpoint up; it scrolls sideways (with `scrollable`) instead of squeezing its columns. */
  wide?: boolean
  /** Number of header columns: how many placeholder cells a loading row has and how wide the empty row is. */
  columns?: number
  /**
   * Draws every row as a card below `sm` (headers hidden, the first cell as the title, a lone badge top right,
   * the other cells as "label: value" lines labelled from their column headers, the actions in the footer).
   * On by default; from `sm` up the table is unchanged.
   */
  phoneCards?: boolean
}

/** The props of the component. */
const props = withDefaults(defineProps<Props>(), {
  scrollable: false,
  label: undefined,
  flush: false,
  loading: false,
  empty: false,
  emptyText: undefined,
  emptyDescription: undefined,
  emptyIcon: undefined,
  density: UiTableDensity.Default,
  wide: false,
  columns: 1,
  phoneCards: true,
})

// The header and data cells read the spacing from here, so it is decided once per table.
provide(TABLE_DENSITY_KEY, toRef(props, 'density'))

/** The table's frame; the phone card labels are read and written inside it. */
const rootEl = ref<HTMLElement | null>(null)

/** Watches rows being added or replaced, so a new or re-read row is labelled too. */
let observer: MutationObserver | null = null

/**
 * Header text of every column position, a header spanning several columns filling each of them.
 *
 * @param table The table element.
 * @returns One header text per column position; an empty string under an empty (actions) header.
 */
const headerLabels = (table: HTMLTableElement): string[] => {
  const labels: string[] = []
  const headerRows = table.querySelectorAll<HTMLTableRowElement>(':scope > thead > tr')
  const headerRow = headerRows[headerRows.length - 1]
  for (const th of Array.from(headerRow?.querySelectorAll<HTMLTableCellElement>(':scope > th, :scope > td') ?? [])) {
    for (let span = 0; span < (th.colSpan || 1); span++) {
      labels.push(th.dataset.actions === undefined ? (th.textContent?.trim() ?? '') : '')
    }
  }
  return labels
}

/**
 * Whether a cell holds a status badge and nothing else.
 *
 * @param cell The data cell.
 * @returns True when its only element is a kit badge.
 */
const isLoneBadge = (cell: HTMLTableCellElement): boolean =>
  cell.children.length === 1 && cell.children[0]?.classList.contains('ui-badge') === true

/** Elements a row action is made of. */
const CONTROL_SELECTOR = 'a[href], button, [role="button"]'

/**
 * Whether a cell holds row controls and nothing else (every visible word belongs to a link or a button).
 *
 * @param cell The data cell.
 * @returns True when the cell has at least one control and no text outside its controls.
 */
const isControlsOnly = (cell: HTMLTableCellElement): boolean => {
  const controls = Array.from(cell.querySelectorAll<HTMLElement>(CONTROL_SELECTOR))
  if (controls.length === 0) {
    return false
  }
  const controlText = controls.map(control => control.textContent ?? '').join('').replace(/\s+/g, '')
  return (cell.textContent ?? '').replace(/\s+/g, '') === controlText
}

/**
 * Gives every data cell its phone role and label, unless the screen set them on the cell: the first cell is
 * the title, a lone badge the badge, a cell under an empty header the actions, every other cell a line
 * labelled with its column header. Full-width rows (loading, empty) are left as they are.
 */
const labelCells = (): void => {
  const table = rootEl.value?.querySelector('table')
  if (!table) {
    return
  }
  const labels = headerLabels(table)
  for (const row of Array.from(table.querySelectorAll<HTMLTableRowElement>(':scope > tbody > tr'))) {
    const cells = Array.from(row.querySelectorAll<HTMLTableCellElement>(':scope > td, :scope > th'))
    if (cells.length < 2) {
      continue
    }
    let column = 0
    cells.forEach((cell, index) => {
      const header = labels[column] ?? ''
      column += cell.colSpan || 1
      if (!cell.dataset.phone) {
        if (index === 0) {
          cell.dataset.phone = UiTableCellPhone.Title
        } else if (isLoneBadge(cell)) {
          cell.dataset.phone = UiTableCellPhone.Badge
        } else if ((header === '' && labels.length > 0) || (index === cells.length - 1 && isControlsOnly(cell))) {
          cell.dataset.phone = UiTableCellPhone.Actions
        } else {
          cell.dataset.phone = UiTableCellPhone.Field
        }
      }
      if (!cell.dataset.label && header) {
        cell.dataset.label = header
      }
    })
  }
}

onMounted(() => {
  if (!props.phoneCards || !rootEl.value) {
    return
  }
  labelCells()
  observer = new MutationObserver(labelCells)
  observer.observe(rootEl.value, { childList: true, subtree: true })
})

onBeforeUnmount(() => {
  observer?.disconnect()
  observer = null
})
</script>
