/**
 * Unit tests for the words and rules of the Licence product type: the sentence of each refusal code, the names of binding kinds and
 * statuses, and the loose check of an address.
 */
import { describe, expect, it } from 'vitest'
import { isPlausibleLicenceBinding, licenceBindingKindLabel, licenceErrorMessage, licenceStatusLabel, LICENCE_ERROR_KEYS } from '@/lib/licence'
import { licenceStatusTone } from '@/lib/tones'
import { LicenceErrorCode, LicenceStatus } from '@/types/licence'
import { UiTone } from '@/utils/ui/tone'

describe('licenceErrorMessage', () => {
  it('writes the panel own sentence for every code it maps', () => {
    for (const code of Object.values(LicenceErrorCode)) {
      expect(LICENCE_ERROR_KEYS[code]).toMatch(/^errors\.licence\./)
      expect(licenceErrorMessage(code, 'API sentence')).not.toBe('API sentence')
    }
  })

  it('falls back to the API sentence for a code it does not know, or none', () => {
    expect(licenceErrorMessage('SOMETHING_ELSE', 'API sentence')).toBe('API sentence')
    expect(licenceErrorMessage(null, 'API sentence')).toBe('API sentence')
  })
})

describe('licence names and tones', () => {
  it('names a binding kind and a status, and shows an unknown value as received', () => {
    expect(licenceBindingKindLabel('IpAddress')).toBe('IP address')
    expect(licenceBindingKindLabel('Hostname')).toBe('Hostname')
    expect(licenceStatusLabel('Expired')).toBe('Expired')
    expect(licenceStatusLabel('Frozen')).toBe('Frozen')
  })

  it('gives each status a tone, neutral for an unknown one', () => {
    expect(licenceStatusTone(LicenceStatus.Active)).toBe(UiTone.Success)
    expect(licenceStatusTone(LicenceStatus.Suspended)).toBe(UiTone.Warning)
    expect(licenceStatusTone(LicenceStatus.Expired)).toBe(UiTone.Danger)
    expect(licenceStatusTone('Frozen')).toBe(UiTone.Neutral)
  })
})

describe('isPlausibleLicenceBinding', () => {
  it('takes an address and a hostname, and refuses empty text, inner spaces and an overlong text', () => {
    expect(isPlausibleLicenceBinding('203.0.113.9')).toBe(true)
    expect(isPlausibleLicenceBinding(' host.example ')).toBe(true)
    expect(isPlausibleLicenceBinding('   ')).toBe(false)
    expect(isPlausibleLicenceBinding('host .example')).toBe(false)
    expect(isPlausibleLicenceBinding('a'.repeat(254))).toBe(false)
  })
})
