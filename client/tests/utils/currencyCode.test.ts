/**
 * Unit tests for withCurrencyCode: the code after an amount, once, and nothing when it is not known.
 */
import { describe, expect, it } from 'vitest'
import { withCurrencyCode } from '~/utils/currencyCode'

describe('withCurrencyCode', () => {
  it('prints the code after the amount, kept on its line', () => {
    expect(withCurrencyCode('$2.99', 'USD')).toBe('$2.99 USD')
    expect(withCurrencyCode('1,078 ֏', 'amd')).toBe('1,078 ֏ AMD')
  })

  it('does not repeat a code the amount already carries', () => {
    expect(withCurrencyCode('CHF 5.00', 'CHF')).toBe('CHF 5.00')
    expect(withCurrencyCode('5.00 chf', 'CHF')).toBe('5.00 chf')
  })

  it('adds the code beside a symbol that only contains some of its letters', () => {
    expect(withCurrencyCode('US$2.99', 'USD')).toBe('US$2.99 USD')
  })

  it('leaves the amount alone when the currency is not known', () => {
    expect(withCurrencyCode('2.99', null)).toBe('2.99')
    expect(withCurrencyCode('2.99', ' ')).toBe('2.99')
  })
})
