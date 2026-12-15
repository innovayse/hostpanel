/**
 * The ISO 4217 code printed after a formatted amount.
 *
 * A symbol alone does not name a currency (`$` is used by more than twenty), and card schemes ask a shop
 * to state the currency of every price, so both money formatters end with the code.
 *
 * @module utils/currencyCode
 */

/** Keeps the code on the line of its amount. */
const NO_BREAK_SPACE = ' '

/**
 * Appends a currency code to a formatted amount.
 *
 * An amount that already carries the code as a word is returned as it is: an operator may have configured
 * the code itself as the prefix or suffix, and `Intl` prints the code for a currency with no symbol.
 *
 * @param text - The formatted amount, e.g. `$2.99`.
 * @param code - ISO 4217 code; empty or absent when the currency is not known.
 * @returns The amount with its code, e.g. `$2.99 USD`.
 */
export const withCurrencyCode = (text: string, code: string | null | undefined): string => {
  const upper = code?.trim().toUpperCase()
  if (!upper || text.toUpperCase().split(/[^A-Z]+/).includes(upper)) {
    return text
  }
  return `${text}${NO_BREAK_SPACE}${upper}`
}
