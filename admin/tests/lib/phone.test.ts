/**
 * Tests for `needsPhoneUpdate`: a stored phone outside E.164 is a legacy value the form asks to update.
 */
import { describe, expect, it } from 'vitest'
import { needsPhoneUpdate } from '@/lib/phone'

describe('needsPhoneUpdate', () => {
  it('asks nothing of a phone stored in E.164 or of no phone', () => {
    expect(needsPhoneUpdate('+37410123456')).toBe(false)
    expect(needsPhoneUpdate(null)).toBe(false)
    expect(needsPhoneUpdate('  ')).toBe(false)
  })

  it('asks to update a legacy value', () => {
    expect(needsPhoneUpdate('ask reception')).toBe(true)
    expect(needsPhoneUpdate('+1 555 0100')).toBe(true)
    expect(needsPhoneUpdate('+0123456')).toBe(true)
  })
})
