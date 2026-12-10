<template>
  <UiCountUp v-if="parsed" :value="parsed.number" :format="format" :suffix="parsed.suffix" />
  <UiText v-else :as="UiTextTag.Span" size="inherit" tone="inherit">{{ value }}</UiText>
</template>

<script setup lang="ts">
/**
 * MarketingFigure: an operator-written headline figure ("99.9%", "1 200+", "24/7") that counts up when it is seen.
 *
 * The figure is the operator's text, so it is read, never reworded: a leading text, one number and a trailing text
 * ("99.9" with "%", "150" with "+"). The number counts up with the same digits after the point and the same digit
 * grouping the operator wrote; anything that is not one number ("24/7", "Tier III") is shown as written.
 */
import { computed } from 'vue'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of MarketingFigure. */
interface Props {
  /** The figure as the operator wrote it. */
  value: string
}

/** Props of the figure. */
const props = defineProps<Props>()

/** The active language, used when the operator grouped the digits. */
const { locale } = useI18n()

/** A figure that is one number with optional text around it; the number may carry spaces, commas or a point. */
const FIGURE = /^(\D*?)(\d[\d\s.,]*\d|\d)([^\d]*)$/

/** A grouping separator: a space or comma followed by exactly three digits. */
const GROUPING = /[\s,](?=\d{3}(?:\D|$))/g

/** The figure taken apart; null when it is not one number. */
interface ParsedFigure {
  /** Text before the number. */
  prefix: string
  /** The number. */
  number: number
  /** Text after the number. */
  suffix: string
  /** Digits after the decimal point. */
  decimals: number
  /** Whether the operator grouped the thousands. */
  grouped: boolean
}

/** The operator's figure split into its parts, or null when it is not a single number. */
const parsed = computed<ParsedFigure | null>(() => {
  const match = FIGURE.exec(props.value.trim())
  if (!match) {
    return null
  }
  const digits = match[2] ?? ''
  const normalised = digits.replace(GROUPING, '').replace(',', '.')
  const number = Number(normalised)
  if (!Number.isFinite(number)) {
    return null
  }
  return {
    prefix: match[1] ?? '',
    number,
    suffix: match[3] ?? '',
    decimals: normalised.includes('.') ? (normalised.split('.')[1] ?? '').length : 0,
    grouped: normalised.length !== digits.replace(',', '.').length,
  }
})

/**
 * Writes the running number the way the operator wrote the figure.
 *
 * @param value - The running number.
 * @returns The prefix and the number, without the suffix.
 */
const format = (value: number): string => {
  const figure = parsed.value
  if (!figure) {
    return props.value
  }
  const number = figure.grouped
    ? new Intl.NumberFormat(locale.value, { minimumFractionDigits: figure.decimals, maximumFractionDigits: figure.decimals }).format(value)
    : value.toFixed(figure.decimals)
  return `${figure.prefix}${number}`
}
</script>
