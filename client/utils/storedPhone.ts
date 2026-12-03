/**
 * The form the server stores a phone number in. A number the server could parse is stored in
 * ITU-T E.164 (`+` and up to fifteen digits); anything else is a legacy value saved before numbers
 * were validated. A form keeps such a value as it is, so the rest of the form still saves, and
 * asks for it to be updated.
 *
 * @module utils/storedPhone
 */

/** A `+`, a country calling code that does not start with 0, and at most fifteen digits in all. */
const E164 = /^\+[1-9]\d{1,14}$/

/**
 * Tells whether a stored phone number needs updating: present, but not in E.164.
 *
 * @param phone - The stored value; absent or blank needs nothing.
 * @returns True when the value is a legacy number the server could not read.
 */
export const needsPhoneUpdate = (phone: string | null | undefined): boolean => {
  const value = (phone ?? '').trim()
  return value !== '' && !E164.test(value)
}
