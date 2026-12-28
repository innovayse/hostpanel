/**
 * Unit tests for the payer rules: which person a choice stands for and when a person is complete.
 *
 * @module tests/utils/payer.test
 */

import { describe, expect, it } from 'vitest'
import { PayerChoice } from '~/types/payerchoice'
import { emptyPayerSelection, isPersonComplete, isSamePerson, payerOf } from '~/utils/payer'

/** The account owner. */
const ACCOUNT = { firstName: 'Ada', lastName: 'L', phone: '+374', email: 'ada@example.test' }

/** Another person. */
const OTHER = { firstName: 'Bo', lastName: 'K', phone: '+1', email: 'bo@example.test' }

describe('payer rules', () => {
  it('starts both choices from the account', () => {
    expect(payerOf(emptyPayerSelection(), ACCOUNT)).toEqual(ACCOUNT)
    expect(payerOf({ choice: PayerChoice.Other, own: null, other: null }, ACCOUNT)).toEqual(ACCOUNT)
  })

  it('keeps each choice\'s own edits apart', () => {
    expect(payerOf({ choice: PayerChoice.Self, own: null, other: OTHER }, ACCOUNT)).toEqual(ACCOUNT)
    expect(payerOf({ choice: PayerChoice.Other, own: null, other: OTHER }, ACCOUNT)).toEqual(OTHER)
  })

  it.each([
    [ACCOUNT, true],
    [{ ...ACCOUNT, phone: null }, false],
    [{ ...ACCOUNT, firstName: '  ' }, false],
  ])('tells whether %j is complete', (person, complete) => {
    expect(isPersonComplete(person)).toBe(complete)
  })

  it('compares all four fields', () => {
    expect(isSamePerson(ACCOUNT, { ...ACCOUNT })).toBe(true)
    expect(isSamePerson(ACCOUNT, { ...ACCOUNT, phone: '+2' })).toBe(false)
  })
})
