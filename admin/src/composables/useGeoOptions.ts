/** Country and phone-code options built from the geo atlas, shared by the client forms. */
import { computed } from 'vue'
import CountriesData from '@innovayse/geo-atlas/lite'
import { translate } from '@/lib/translate'

/**
 * Provides geo-atlas based country and phone code options for UiSelect dropdowns.
 * Eliminates duplication across AddClientView, ClientProfileView, and ContactFormModal.
 *
 * @returns Country options, phone code options, and phone code resolver.
 */
export const useGeoOptions = () => {
  /** All countries from geo-atlas. The `/lite` entry carries only the country list; the root entry would bundle the multi-megabyte per-country state and city data this app never reads. */
  const geoCountries = CountriesData.getCountries()

  /** Country options for the UiSelect dropdown, sourced from geo-atlas. */
  const countryOptions = computed<{ value: string; label: string; displayLabel: string }[]>(() =>
    [{ value: '', label: translate('ui.selectCountry'), displayLabel: translate('ui.selectCountry') },
     ...geoCountries.filter(c => c.iso2).map(c => ({
       value: String(c.iso2),
       label: `${c.emoji ?? ''} ${c.name}`,
       displayLabel: `${c.emoji ?? ''} ${c.name}`,
     }))]
  )

  /** Phone code options keyed by ISO2 for uniqueness; the search also matches the native name and the ISO code. */
  const phoneCodeOptions = computed<{ value: string; label: string; displayLabel: string; keywords: string }[]>(() =>
    geoCountries
      .filter(c => c.phone && c.name && c.iso2)
      .map(c => ({
        value: String(c.iso2),
        label: `${c.emoji ?? ''} +${c.phone}`,
        displayLabel: `${c.emoji ?? ''} ${c.name} (+${c.phone})`,
        keywords: [c.native, c.iso2].filter(Boolean).join(' '),
      }))
      .sort((a, b) => a.displayLabel.localeCompare(b.displayLabel))
  )

  /**
   * Resolves the phone code for a given country ISO2 code.
   *
   * @param countryIso2 - The ISO2 country code.
   * @returns The phone code string (e.g. "+1"), defaults to "+1" if not found.
   */
  const resolvePhoneCode = (countryIso2: string): string => {
    const c = geoCountries.find(g => g.iso2 === countryIso2)
    return c?.phone ? `+${c.phone}` : '+1'
  }

  /**
   * Parses a phone string into country ISO2 and number parts.
   *
   * @param phone - Full phone string (e.g. "+1 5551234567").
   * @returns Object with countryIso2 and number.
   */
  const parsePhone = (phone: string): { countryIso2: string; number: string } => {
    const match = phone.match(/^(\+\d+)\s+(.+)$/)
    if (match) {
      const code = match[1]
      const found = geoCountries.find(g => g.phone && `+${g.phone}` === code)
      // Group 2 is mandatory in the regex above, so it is always present; falling back to
      // the whole phone string keeps the same shape as the unmatched return below.
      if (found?.iso2) {
        return { countryIso2: String(found.iso2), number: match[2] ?? phone }
      }
    }
    // E.164, the form the server stores ("+37410123456"): calling codes are prefix-free, so the
    // first one to three digits that name a country are its code and the rest is the national number.
    const e164 = phone.match(/^\+(\d{2,15})$/)
    if (e164?.[1]) {
      const digits = e164[1]
      for (let length = 1; length <= 3; length++) {
        const code = digits.slice(0, length)
        const found = geoCountries.find(g => g.iso2 && g.phone && String(g.phone) === code)
        if (found?.iso2) {
          return { countryIso2: String(found.iso2), number: digits.slice(length) }
        }
      }
    }
    return { countryIso2: 'US', number: phone }
  }

  /**
   * Builds the phone value a form sends. When the country and number still read exactly as the
   * stored value was split, the stored value is sent back untouched, so a legacy number the server
   * cannot parse never blocks saving the other fields; any edit sends the newly typed number.
   *
   * @param countryIso2 - The selected phone country.
   * @param number - The national number as typed.
   * @param stored - The value the record holds today, or null when it has none.
   * @returns The value to send, or null when the number is blank.
   */
  const composePhone = (countryIso2: string, number: string, stored: string | null): string | null => {
    const typed = number.trim()
    if (!typed) {
      return null
    }
    if (stored) {
      const parsed = parsePhone(stored)
      if (parsed.countryIso2 === countryIso2 && parsed.number.trim() === typed) {
        return stored
      }
    }
    return `${resolvePhoneCode(countryIso2)} ${typed}`
  }

  return { geoCountries, countryOptions, phoneCodeOptions, resolvePhoneCode, parsePhone, composePhone }
}
