/**
 * Unit tests for `constants/contactChannel.ts`.
 *
 * @module tests/constants/contactChannel.test
 */

import { describe, expect, it } from 'vitest'
import { CONTACT_CHANNEL_MAX_ENTRIES, CONTACT_CHANNEL_SCHEMES, MAILTO_PREFIX, TEL_PREFIX } from '~/constants/contactChannel'

describe('contact channel constants', () => {
  it('has the mail and telephone link schemes', () => {
    expect(MAILTO_PREFIX).toBe('mailto:')
    expect(TEL_PREFIX).toBe('tel:')
  })

  it('allows only https, mailto and tel addresses, and ten entries like the backend', () => {
    expect(CONTACT_CHANNEL_SCHEMES).toEqual(['https://', 'mailto:', 'tel:'])
    expect(CONTACT_CHANNEL_MAX_ENTRIES).toBe(10)
  })
})
