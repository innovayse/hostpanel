/**
 * Tests of `joinTitle`: blank parts are skipped and a title never ends with a separator.
 *
 * @module tests/composables/usePortalTitle
 */

import { describe, expect, it } from 'vitest'
import { joinTitle } from '~/composables/usePortalTitle'

describe('joinTitle', () => {
  it('skips blank, null and undefined parts', () => {
    expect(joinTitle(['', null, undefined, '  ', 'Invoices', 'Site'])).toBe(joinTitle(['Invoices', 'Site']))
  })

  it('returns an empty string when every part is blank', () => {
    expect(joinTitle(['', ' ', null])).toBe('')
  })

  it('returns a single part as it is', () => {
    expect(joinTitle([undefined, 'Invoices', ''])).toBe('Invoices')
  })

  it('never ends with a separator when the last part is blank', () => {
    const title = joinTitle(['INV-1', 'Invoices', ''])
    expect(title).toContain('Invoices')
    expect(title.trimEnd()).not.toMatch(/[|\-–—·]$/)
  })
})
