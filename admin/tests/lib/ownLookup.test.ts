/**
 * Tests for the prototype-safe lookup: a key the table holds yields its value, an unknown key and a name inherited from
 * the object prototype yield undefined.
 */
import { describe, expect, it } from 'vitest'
import { ownValue } from '@/lib/ownLookup'

/** A table keyed by wire values. */
const TABLE: Readonly<Record<string, string>> = { InvoicePaid: 'billing.kind.invoicePaid' }

describe('ownValue', () => {
  it('returns the value of a key the table holds', () => {
    expect(ownValue(TABLE, 'InvoicePaid')).toBe('billing.kind.invoicePaid')
  })

  it('returns undefined for a key the table does not hold', () => {
    expect(ownValue(TABLE, 'Unknown')).toBeUndefined()
  })

  it('never answers a name inherited from the prototype', () => {
    expect(ownValue(TABLE, 'constructor')).toBeUndefined()
    expect(ownValue(TABLE, 'toString')).toBeUndefined()
  })
})
