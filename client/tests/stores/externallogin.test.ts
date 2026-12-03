/**
 * Tests for `stores/externallogin.ts`, through the real API composable and transport against a
 * stub server: the providers, the linked logins and the actions the sign-in page and the profile
 * card render from.
 *
 * @module tests/stores/externallogin.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { startTransport } from '../helpers/stubTransport'
import { requestsTo, routeTable } from '../helpers/stubRoutes'
import type { StubRouteTable } from '../helpers/stubRoutes'
import type { StubServer } from '../helpers/stubServer'
import { useExternalLoginStore } from '~/stores/externallogin'
import { ActionOutcome } from '~/types/actionoutcome'

/** The BFF path of the provider list. */
const PROVIDERS = '/api/portal/auth/external/providers'

/** The BFF path of the linked logins. */
const LOGINS = '/api/portal/auth/external-logins'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test, by `METHOD /path`. */
let table: StubRouteTable

/** The spy standing in for `location.assign`. */
let assign: ReturnType<typeof vi.fn>

/** Two offered providers. */
const providers = [
  { providerKey: 'acme', displayName: 'Acme', iconUrl: '/api/auth/external/acme/icon' },
  { providerKey: 'globex', displayName: 'Globex', iconUrl: null }
]

/** The login linked to the acme provider. */
const acmeLogin = { providerKey: 'acme', displayName: 'Acme', email: 'ada@example.com', linkedAt: '2026-01-02T03:04:05Z' }

beforeEach(async () => {
  setActivePinia(createPinia())
  table = {}
  stub = await startTransport(routeTable(table))
  assign = vi.fn()
  vi.stubGlobal('location', { ...window.location, assign })
})

afterEach(async () => {
  vi.unstubAllGlobals()
  await stub.close()
})

describe('external login store', () => {
  it('loads the providers and lists the unlinked ones', async () => {
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }
    const store = useExternalLoginStore()

    await store.loadProviders()
    await store.loadLogins()

    expect(store.providers).toHaveLength(2)
    expect(store.unlinkedProviders.map(provider => provider.providerKey)).toEqual(['globex'])
  })

  it('leaves the providers empty when the read fails', async () => {
    const store = useExternalLoginStore()

    await store.loadProviders()

    expect(store.providers).toEqual([])
  })

  it('treats the only login of a passwordless account as the last method', async () => {
    table[`GET ${LOGINS}`] = { body: { hasPassword: false, logins: [acmeLogin] } }
    const store = useExternalLoginStore()

    await store.loadLogins()

    expect(store.isLastMethod).toBe(true)
  })

  it('does not treat a login as the last method while a password exists', async () => {
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }
    const store = useExternalLoginStore()

    await store.loadLogins()

    expect(store.isLastMethod).toBe(false)
  })

  it('starts a sign-in and hands the browser to the provider', async () => {
    table['POST /api/portal/auth/external/acme/start'] = { body: { authorizationUrl: 'https://idp.example/authorize' } }
    const store = useExternalLoginStore()

    const left = await store.signIn('acme', '/client/invoices')

    expect(left).toBe(true)
    expect(assign).toHaveBeenCalledWith('https://idp.example/authorize')
  })

  it('refuses an unsafe authorization address', async () => {
    table['POST /api/portal/auth/external/acme/start'] = { body: { authorizationUrl: 'javascript:alert(1)' } }
    const store = useExternalLoginStore()

    const left = await store.signIn('acme')

    expect(left).toBe(false)
    expect(assign).not.toHaveBeenCalled()
    expect(store.error).not.toBe('')
  })

  it('keeps the API sentence when a link is refused', async () => {
    table['POST /api/portal/auth/external/acme/link'] = { status: 409, body: { detail: 'Already linked.' } }
    const store = useExternalLoginStore()

    const left = await store.link('acme', '/client/account')

    expect(left).toBe(false)
    expect(store.error).toBe('Already linked.')
  })

  it('drops an unlinked login once the API confirmed', async () => {
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }
    table[`DELETE ${LOGINS}/acme`] = { body: { providerKey: 'acme' } }
    const store = useExternalLoginStore()
    await store.loadLogins()

    const outcome = await store.unlink('acme')

    expect(outcome).toBe(ActionOutcome.Succeeded)
    expect(store.logins).toEqual([])
    expect(requestsTo(stub.requests, `${LOGINS}/acme`)).toHaveLength(1)
  })

  it('keeps the login and the sentence when the API refuses the unlink', async () => {
    table[`GET ${LOGINS}`] = { body: { hasPassword: false, logins: [acmeLogin] } }
    table[`DELETE ${LOGINS}/acme`] = { status: 409, body: { detail: 'Last method.' } }
    const store = useExternalLoginStore()
    await store.loadLogins()

    const outcome = await store.unlink('acme')

    expect(outcome).toBe(ActionOutcome.Failed)
    expect(store.logins).toHaveLength(1)
    expect(store.error).toBe('Last method.')
  })
})
