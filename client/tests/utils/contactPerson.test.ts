/**
 * Tests for `utils/contactPerson.ts`: what a person form starts from and which refusals are its own.
 */
import { describe, expect, it } from 'vitest'
import { makeClientUser } from '~/tests/helpers/clientUser'
import { emptyPerson, personErrors, personFromProfile } from '~/utils/contactPerson'

describe('emptyPerson', () => {
  it('has every field empty and is a new object each time', () => {
    expect(emptyPerson()).toEqual({ firstName: '', lastName: '', phone: '', email: '' })
    expect(emptyPerson()).not.toBe(emptyPerson())
  })
})

describe('personFromProfile', () => {
  it('takes the name, phone and e-mail of the account', () => {
    const profile = makeClientUser({ firstName: 'Ada', lastName: 'Lovelace', phone: '+37410123456', email: 'ada@example.com' })

    expect(personFromProfile(profile)).toEqual({
      firstName: 'Ada', lastName: 'Lovelace', phone: '+37410123456', email: 'ada@example.com'
    })
  })

  it('leaves the phone empty when the account has none, and everything while it is unread', () => {
    expect(personFromProfile(makeClientUser({ phone: null })).phone).toBe('')
    expect(personFromProfile(null)).toEqual(emptyPerson())
  })
})

describe('personErrors', () => {
  it('keeps the refusals of one person, by its own field names', () => {
    const errors = { 'payer.phone': 'No phone', 'payer.email': 'No e-mail', 'technical.phone': 'Other', paymentMethod: 'Other' }

    expect(personErrors(errors, 'payer')).toEqual({ phone: 'No phone', email: 'No e-mail' })
  })
})
