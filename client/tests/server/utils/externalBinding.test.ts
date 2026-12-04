/**
 * Tests for `server/utils/externalBinding.ts`: the binding token lives in an HttpOnly cross-site cookie pinned to this
 * origin, is read back as presented, and is cleared with the same attributes it was written with.
 *
 * @module tests/server/utils/externalBinding.test
 */

import { describe, expect, it } from 'vitest'
import { makeEvent } from '../../helpers/bffHarness'
import {
  clearBindingCookie,
  EXTERNAL_BINDING_COOKIE,
  EXTERNAL_BINDING_MAX_AGE,
  readBindingCookie,
  setBindingCookie
} from '~/server/utils/externalBinding'

describe('external binding cookie', () => {
  it('is written HttpOnly, Secure, SameSite=None on the whole origin, for ten minutes', () => {
    const event = makeEvent()

    setBindingCookie(event, 'bind-1')

    expect(event.written[EXTERNAL_BINDING_COOKIE]).toEqual({
      value: 'bind-1',
      options: { maxAge: EXTERNAL_BINDING_MAX_AGE, httpOnly: true, secure: true, sameSite: 'none', path: '/' }
    })
  })

  it('is a host-prefixed cookie, which a browser only accepts Secure and without a Domain', () => {
    expect(EXTERNAL_BINDING_COOKIE.startsWith('__Host-')).toBe(true)
  })

  it('reads back the token the browser presented', () => {
    expect(readBindingCookie(makeEvent({ cookies: { [EXTERNAL_BINDING_COOKIE]: 'bind-1' } }))).toBe('bind-1')
  })

  it('reads null when the browser sent none', () => {
    expect(readBindingCookie(makeEvent())).toBeNull()
  })

  it('is cleared by name', () => {
    const event = makeEvent()

    clearBindingCookie(event)

    expect(event.deleted).toEqual([EXTERNAL_BINDING_COOKIE])
  })
})
