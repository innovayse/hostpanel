/** The shape of a removable value chip (`UiValueChips`). */

/** One entered value. */
export interface UiValueChip {
  /** Identifies the value; reported on removal. */
  key: number
  /** The value as read, already translated. */
  label: string
  /** Name of the remove button, already translated. */
  removeLabel: string
  /** Test id of the chip. */
  testid: string
  /** Test id of the remove button. */
  removeTestid: string
  /** Marks a value that is no longer acceptable. */
  invalid?: boolean
}
