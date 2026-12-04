/**
 * Tests for `utils/externalSignIn.ts`: the sentence key of an error code and the pending token of a fragment.
 *
 * @module tests/utils/externalSignIn.test
 */

import { describe, expect, it } from 'vitest'
import { externalErrorKey, externalTwoFactorToken } from '~/utils/externalSignIn'

describe('externalErrorKey', () => {
  it('names the sentence of a known code', () => {
    expect(externalErrorKey('EXTERNAL_LOGIN_ALREADY_LINKED')).toBe('client.externalLogin.errors.EXTERNAL_LOGIN_ALREADY_LINKED')
  })

  it.each([['SOMETHING_ELSE'], [undefined], [42]])('falls back to the generic sentence for %s', (code) => {
    expect(externalErrorKey(code)).toBe('client.externalLogin.errors.EXTERNAL_SIGN_IN_UNAUTHORIZED')
  })
})

describe('externalTwoFactorToken', () => {
  it('reads the token from the fragment', () => {
    expect(externalTwoFactorToken('#externalTwoFactor=abc.def')).toBe('abc.def')
  })

  it('answers empty when the fragment carries none', () => {
    expect(externalTwoFactorToken('')).toBe('')
    expect(externalTwoFactorToken('#other=1')).toBe('')
  })
})
