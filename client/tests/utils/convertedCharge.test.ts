/**
 * Unit tests for convertedChargeAmount: the estimate of what a gateway that charges another currency takes.
 */
import { describe, expect, it } from 'vitest'
import { convertedChargeAmount } from '~/utils/convertedCharge'

describe('convertedChargeAmount', () => {
  it('converts at the rate and rounds up to the charge currency decimals', () => {
    expect(convertedChargeAmount(2.99, { currency: 'AMD', rate: 390.5, decimals: 0 })).toBe(1168)
  })

  it('rounds 1166.1 up to 1167 without floating-point noise pushing it further', () => {
    expect(convertedChargeAmount(2.99, { currency: 'AMD', rate: 390, decimals: 0 })).toBe(1167)
  })

  it('rounds up to cents for a two-decimal charge currency', () => {
    expect(convertedChargeAmount(1000, { currency: 'USD', rate: 0.002561, decimals: 2 })).toBe(2.57)
  })

  it.each([null, undefined, 0, -1, Number.NaN])('gives nothing for %s', (amount) => {
    expect(convertedChargeAmount(amount, { currency: 'AMD', rate: 390, decimals: 0 })).toBeNull()
  })
})
