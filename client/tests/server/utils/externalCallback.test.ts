/**
 * Tests for `server/utils/externalCallback.ts`: the provider's return completes the round trip through the route's backend
 * call and redirects to where the outcome belongs, never to an outside address, never with a body, and without
 * keeping the binding cookie.
 *
 * @module tests/server/utils/externalCallback.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { makeEvent, startBackend, storedSession } from '../../helpers/bffHarness'
import type { StubServer } from '../../helpers/stubServer'
import { completeExternalCallback, toParameterMap } from '~/server/utils/externalCallback'
import { EXTERNAL_BINDING_COOKIE } from '~/server/utils/externalBinding'
import type { ExternalCallbackResult } from '~/types/externalcallbackresult'
import { SessionCookie } from '~/constants/sessionCookie'

/** The stub playing the C# API; sessions need the harness runtime, not this stub's answers. */
let backend: StubServer

beforeEach(async () => {
  backend = await startBackend()
})

afterEach(async () => {
  await backend.close()
})

/**
 * Completes a round trip whose backend answer is the given result.
 *
 * @param result - What the backend answers.
 * @param returnedBindings - Collects the binding tokens the backend call was given.
 * @returns The event and what the callback answered.
 */
const run = async (result: ExternalCallbackResult, returnedBindings: (string | null)[] = []) => {
  const event = makeEvent({ cookies: { [EXTERNAL_BINDING_COOKIE]: 'bind-1' } })
  const answer = await completeExternalCallback(event, 'google', async (bindingToken) => {
    returnedBindings.push(bindingToken)
    return result
  })
  return { event, answer }
}

describe('completeExternalCallback', () => {
  it('hands the binding token to the backend call, clears the cookie and forbids caching', async () => {
    const tokens: (string | null)[] = []

    const { event } = await run({ outcome: 'SignedIn', accessToken: 'jwt' }, tokens)

    expect(tokens).toEqual(['bind-1'])
    expect(event.deleted).toContain(EXTERNAL_BINDING_COOKIE)
    expect(event.responseHeaders).toMatchObject({ 'cache-control': 'no-store', 'referrer-policy': 'no-referrer' })
  })

  it('passes null when the browser presented no binding', async () => {
    const tokens: (string | null)[] = []

    await completeExternalCallback(makeEvent(), 'google', async (bindingToken) => {
      tokens.push(bindingToken)
      return { outcome: 'Linked' }
    })

    expect(tokens).toEqual([null])
  })

  it('starts the session and lands on the dashboard after a sign-in', async () => {
    const { event, answer } = await run({ outcome: 'SignedIn', accessToken: 'jwt', expiresIn: 600 })

    expect(answer).toBe('/client/dashboard')
    expect(await storedSession({ [SessionCookie.Session]: event.written[SessionCookie.Session]?.value ?? '' })).toMatchObject({ accessToken: 'jwt' })
  })

  it('returns to the local page the backend names after a sign-in', async () => {
    const { answer } = await run({ outcome: 'SignedIn', accessToken: 'jwt', returnPath: '/client/invoices' })

    expect(answer).toBe('/client/invoices')
  })

  it.each(['https://evil.example/x', '//evil.example', '/a\\b'])('ignores the return path %s, which is not inside this app', async (returnPath) => {
    const { answer } = await run({ outcome: 'SignedIn', accessToken: 'jwt', returnPath })

    expect(answer).toBe('/client/dashboard')
  })

  it('sends the pending token to the sign-in page in the fragment, never the query, for the second factor', async () => {
    const { answer } = await run({ outcome: 'TwoFactorRequired', pendingToken: 'a b' })

    expect(answer).toBe('/client/login#externalTwoFactor=a%20b')
  })

  it('lands on the account details tab with the linked provider after a link', async () => {
    const { answer } = await run({ outcome: 'Linked', providerKey: 'github' })

    expect(answer).toBe('/client/account?tab=details&externalLinked=github')
  })

  it('names the route provider when the backend names none, and keeps a local return path', async () => {
    const { answer } = await run({ outcome: 'Linked', returnPath: '/client/account?tab=payment' })

    expect(answer).toBe('/client/account?tab=payment&externalLinked=google')
  })

  it.each([
    ['a sign-in without a token', { outcome: 'SignedIn' }],
    ['a second factor without a token', { outcome: 'TwoFactorRequired' }]
  ] as const)('answers %s with the generic error on the sign-in page', async (_name, result) => {
    const { answer } = await run(result)

    expect(answer).toBe('/client/login?externalError=EXTERNAL_SIGN_IN_UNAUTHORIZED')
  })

  it('sends the code of a refusal to the sign-in page', async () => {
    const event = makeEvent()

    const answer = await completeExternalCallback(event, 'google', async () => {
      throw Object.assign(new Error('refused'), { data: { code: 'EXTERNAL_LINK_CONFLICT' } })
    })

    expect(answer).toBe('/client/login?externalError=EXTERNAL_LINK_CONFLICT')
  })

  it.each([
    ['a code that is not SCREAMING_SNAKE', { data: { code: 'oops <script>' } }],
    ['no code at all', {}]
  ])('falls back to the generic error for %s', async (_name, thrown) => {
    const answer = await completeExternalCallback(makeEvent(), 'google', async () => {
      throw Object.assign(new Error('refused'), thrown)
    })

    expect(answer).toBe('/client/login?externalError=EXTERNAL_SIGN_IN_UNAUTHORIZED')
  })
})

describe('toParameterMap', () => {
  it('keeps text values, the first of a repeated one, and drops everything else', () => {
    expect(toParameterMap({ code: 'abc', state: ['s1', 's2'], n: 3, o: { a: 1 }, empty: [] })).toEqual({ code: 'abc', state: 's1' })
  })

  it.each([null, undefined, 'text', 7])('answers an empty map for %s', (source) => {
    expect(toParameterMap(source)).toEqual({})
  })
})
