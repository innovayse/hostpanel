/**
 * Tests for `utils/returnPath.ts`: which return paths are followed after signing in, and the
 * sign-in URL that carries one.
 *
 * @module tests/utils/returnPath.test
 */

import { describe, expect, it } from 'vitest'
import {
  isInternalPath,
  isPrivateClientPath,
  isPublicClientPath,
  loginPathWithReturn,
  safeReturnPath,
  signInPath,
  withSignInPrompt,
  withoutSignInPrompt
} from '~/utils/returnPath'

describe('isPublicClientPath', () => {
  it('is true for the public pages and what is below them, ignoring query and hash', () => {
    expect(isPublicClientPath('/login')).toBe(true)
    expect(isPublicClientPath('/login?redirect=%2Fclient%2Finvoices')).toBe(true)
    expect(isPublicClientPath('/reset-password/abc')).toBe(true)
  })

  it.each(['/ru/login', '/hy/register', '/ru/reset-password/abc?token=1'])(
    'is true for the localized form %s',
    (path) => {
      expect(isPublicClientPath(path)).toBe(true)
    }
  )

  it('is false for a localized page that needs a session', () => {
    expect(isPublicClientPath('/ru/invoices')).toBe(false)
    expect(isPublicClientPath('/ru')).toBe(false)
    expect(isPublicClientPath('/en/client/login')).toBe(false)
  })

  it('is false for pages that need a session', () => {
    expect(isPublicClientPath('/invoices')).toBe(false)
    expect(isPublicClientPath('/loginx')).toBe(false)
  })
})

describe('isPrivateClientPath', () => {
  it.each(['/dashboard', '/invoices/7?tab=pay', '/ru/account', '/apps/acme/sites'])(
    'is true for the signed-in page %s',
    (path) => {
      expect(isPrivateClientPath(path)).toBe(true)
    }
  )

  it.each(['/', '/hosting', '/domains/transfer', '/cart', '/ru/faq', '/login', '/hy/register', '/clientx/a'])(
    'is false for the open or public page %s',
    (path) => {
      expect(isPrivateClientPath(path)).toBe(false)
    }
  )
})

describe('isInternalPath', () => {
  it('accepts a path inside the app', () => {
    expect(isInternalPath('/invoices/7?tab=pay#top')).toBe(true)
  })

  it.each([
    ['an absolute URL', 'https://evil.example/x'],
    ['a protocol-relative URL', '//evil.example/x'],
    ['a backslash form', '/\\evil.example'],
    ['a control character', '/\nHost: x'],
    ['no leading slash', 'client/invoices'],
    ['an empty string', ''],
    ['an array', ['/invoices']],
    ['nothing', undefined]
  ])('rejects %s', (_label, value) => {
    expect(isInternalPath(value)).toBe(false)
  })
})

describe('safeReturnPath', () => {
  it('returns an internal path unchanged', () => {
    expect(safeReturnPath('/invoices/7')).toBe('/invoices/7')
  })

  it('falls back to the dashboard for an unsafe or missing value', () => {
    expect(safeReturnPath('https://evil.example')).toBe('/dashboard')
    expect(safeReturnPath(undefined)).toBe('/dashboard')
  })

  it('does not return to a public page, which would loop', () => {
    expect(safeReturnPath('/login?redirect=%2Fx')).toBe('/dashboard')
  })

  it('uses the fallback it is given', () => {
    expect(safeReturnPath(null, '/home')).toBe('/home')
  })
})

describe('loginPathWithReturn', () => {
  it('encodes the page to return to', () => {
    expect(loginPathWithReturn('/invoices/7?x=1')).toBe('/login?redirect=%2Fclient%2Finvoices%2F7%3Fx%3D1')
  })

  it('is the bare sign-in path when already on a public page', () => {
    expect(loginPathWithReturn('/login')).toBe('/login')
  })

  it('is the bare sign-in path for a value that is not an internal path', () => {
    expect(loginPathWithReturn('https://evil.example')).toBe('/login')
  })
})

describe('withSignInPrompt', () => {
  it('adds the flag to a bare path', () => {
    expect(withSignInPrompt('/pricing')).toBe('/pricing?signin=required')
  })

  it('keeps the other query parameters and the hash', () => {
    expect(withSignInPrompt('/hosting?plan=pro&authuser=a%40b.test#top')).toBe('/hosting?plan=pro&authuser=a%40b.test&signin=required#top')
  })

  it('does not repeat a flag that is already there', () => {
    expect(withSignInPrompt('/?signin=required')).toBe('/?signin=required')
  })
})

describe('withoutSignInPrompt', () => {
  it('removes the flag and keeps the rest', () => {
    expect(withoutSignInPrompt('/hosting?signin=required&plan=pro')).toBe('/hosting?plan=pro')
    expect(withoutSignInPrompt('/?signin=required')).toBe('/')
  })
})

describe('signInPath', () => {
  it('returns to the page without the flag and passes the account hint on', () => {
    expect(signInPath('/hosting?signin=required', 'a@b.test'))
      .toBe('/api/portal/auth/sso/authorize?returnTo=%2Fhosting&authuser=a%40b.test')
  })

  it('drops a return address that is not an internal path', () => {
    expect(signInPath('https://elsewhere.test/')).toBe('/api/portal/auth/sso/authorize')
  })
})
