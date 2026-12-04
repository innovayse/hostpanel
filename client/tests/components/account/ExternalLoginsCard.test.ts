/**
 * Unit tests for ExternalLoginsCard: visibility, the unlink guard for the last method, the link
 * buttons of the unlinked providers and the message for the round trip's result. The store, the
 * API composable and the transport run for real against a stub BFF.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { mountAccount } from '~/tests/helpers/mountAccount'
import ExternalLoginsCard from '~/components/account/ExternalLoginsCard.vue'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { stubRoute } from '~/tests/helpers/runtimeStubs'
import { waitUntil } from '~/tests/helpers/waitUntil'

/** The BFF path of the provider list. */
const PROVIDERS = '/api/portal/auth/external/providers'

/** The BFF path of the linked logins. */
const LOGINS = '/api/portal/auth/external-logins'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`. */
let table: StubRouteTable

/** The spy standing in for `router.replace`. */
let replace: ReturnType<typeof vi.fn>

/** Two offered providers. */
const providers = [
  { providerKey: 'acme', displayName: 'Acme', iconUrl: null },
  { providerKey: 'globex', displayName: 'Globex', iconUrl: null }
]

/** The login linked to the acme provider. */
const acmeLogin = { providerKey: 'acme', displayName: 'Acme', email: 'ada@example.com', linkedAt: '2026-01-02T03:04:05Z' }

/**
 * Mounts the card and waits until it has read the providers and the logins.
 *
 * @returns The mounted card.
 */
const mountCard = async (): Promise<ReturnType<typeof mountAccount>> => {
  const wrapper = mountAccount(ExternalLoginsCard)
  await waitUntil(() => expect(requestsTo(stub.requests, LOGINS).length).toBeGreaterThan(0))
  await flushPromises()
  return wrapper
}

beforeEach(async () => {
  setActivePinia(createPinia())
  table = {}
  replace = vi.fn()
  stubRoute({ path: '/client/account', query: {} })
  vi.stubGlobal('useRouter', () => ({ push: vi.fn(), replace, back: vi.fn() }))
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  vi.unstubAllGlobals()
  await stub.close()
})

describe('ExternalLoginsCard', () => {
  it('is not shown without providers or linked logins', async () => {
    table[`GET ${PROVIDERS}`] = { body: [] }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [] } }

    const wrapper = await mountCard()

    expect(wrapper.find('[data-testid="external-logins-card"]').exists()).toBe(false)
  })

  it('lists a linked login with its email and an enabled unlink button', async () => {
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }

    const wrapper = await mountCard()

    expect(wrapper.find('[data-testid="external-login-acme"]').text()).toContain('ada@example.com')
    expect(wrapper.find('[data-testid="external-login-unlink-acme"]').attributes('disabled')).toBeUndefined()
    expect(wrapper.find('[data-testid="external-logins-last-hint"]').exists()).toBe(false)
  })

  it('disables unlink and explains why when it is the last way to sign in', async () => {
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`GET ${LOGINS}`] = { body: { hasPassword: false, logins: [acmeLogin] } }

    const wrapper = await mountCard()

    expect(wrapper.find('[data-testid="external-login-unlink-acme"]').attributes('disabled')).toBeDefined()
    expect(wrapper.find('[data-testid="external-logins-last-hint"]').exists()).toBe(true)
  })

  it('offers a link button only for providers that are not linked', async () => {
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }

    const wrapper = await mountCard()

    expect(wrapper.find('[data-testid="external-login-link-globex"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="external-login-link-acme"]').exists()).toBe(false)
  })

  it('shows a linked login and its provider list is the only thing a linked account needs', async () => {
    table[`GET ${PROVIDERS}`] = { body: [] }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }

    const wrapper = await mountCard()

    expect(wrapper.find('[data-testid="external-logins-card"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="external-logins-available"]').exists()).toBe(false)
  })

  it('unlinks a login and reports it', async () => {
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }
    table[`DELETE ${LOGINS}/acme`] = { body: { providerKey: 'acme' } }
    const wrapper = await mountCard()

    await wrapper.find('[data-testid="external-login-unlink-acme"]').trigger('click')

    await waitUntil(() => expect(wrapper.find('[data-testid="external-logins-success"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="external-login-acme"]').exists()).toBe(false)
  })

  it('shows the sentence for the error code in the address and removes it', async () => {
    stubRoute({ path: '/client/account', query: { externalError: 'EXTERNAL_LOGIN_ALREADY_LINKED' } })
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [] } }

    const wrapper = await mountCard()

    await waitUntil(() => expect(wrapper.find('[data-testid="external-logins-error"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="external-logins-error"]').text()).toContain('client.externalLogin.errors.EXTERNAL_LOGIN_ALREADY_LINKED')
    expect(replace).toHaveBeenCalledWith({ query: {} })
  })

  it('confirms a link that just succeeded and removes the parameter', async () => {
    stubRoute({ path: '/client/account', query: { externalLinked: 'acme' } })
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`GET ${LOGINS}`] = { body: { hasPassword: true, logins: [acmeLogin] } }

    const wrapper = await mountCard()

    await waitUntil(() => expect(wrapper.find('[data-testid="external-logins-success"]').exists()).toBe(true))
    expect(replace).toHaveBeenCalledWith({ query: {} })
  })
})
