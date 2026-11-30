/**
 * Cell spacing shared from a UiTable to its header and data cells.
 *
 * A table decides its spacing once (its `density` prop) and `provide`s it; `UiTableTh` and `UiTableTd`
 * `inject` it, so a screen never restyles the padding of single cells.
 *
 * @module utils/ui/tableDensity
 */

import type { InjectionKey, Ref } from 'vue'
import { UiTableDensity } from '~/utils/ui/enums'

/** Injection key under which UiTable provides its density to the cells. */
export const TABLE_DENSITY_KEY: InjectionKey<Ref<`${UiTableDensity}`>> = Symbol('UiTableDensity')

/** Padding utility per density (literal classes, so Tailwind emits them). */
const PADDING_CLASSES: Record<UiTableDensity, string> = {
  [UiTableDensity.Default]: 'p-4',
  [UiTableDensity.Roomy]: 'p-4 md:p-5',
}

/**
 * Padding classes of a table cell.
 *
 * @param density Spacing of the table the cell sits in.
 * @returns The padding utilities for that spacing.
 */
export const tableCellPadding = (density: `${UiTableDensity}`): string => PADDING_CLASSES[density as UiTableDensity]
