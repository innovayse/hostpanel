/**
 * Unit tests for useLegalIdentity's card mark parsing.
 */
import { describe, expect, it } from 'vitest'
import { parseCardMarks } from '~/composables/useLegalIdentity'

describe('parseCardMarks', () => {
  it('keeps known marks once, in order, case and spaces ignored', () => {
    expect(parseCardMarks(' Visa,mastercard , visa,foo,ARCA')).toEqual(['visa', 'mastercard', 'arca'])
  })

  it('is empty for an empty setting', () => {
    expect(parseCardMarks('')).toEqual([])
  })
})
