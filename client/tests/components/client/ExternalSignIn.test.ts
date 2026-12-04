/**
 * Unit tests for ExternalSignIn: nothing while no provider is offered, one button per provider with its icon, and the
 * sign-in started through the store. The store, the API composable and the transport run for real against a stub BFF.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ExternalSignIn from '~/components/client/ExternalSignIn.vue'
import { bodyOf } from '~/tests/helpers/requestBody'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'

/** The BFF path of the provider list. */
const PROVIDERS = '/api/portal/auth/external/providers'

/** The BFF path that starts a sign-in with the acme provider. */
const START_ACME = '/api/portal/auth/external/acme/start'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`. */
let table: StubRouteTable

/** The spy standing in for `location.assign`. */
let assign: ReturnType<typeof vi.fn>

/** Two offered providers, the first with an icon. */
const providers = [
  { providerKey: 'acme', displayName: 'Acme', iconUrl: '/icon/acme' },
  { providerKey: 'globex', displayName: 'Globex', iconUrl: null }
]

/**
 * Mounts the block and waits until it has read the providers.
 *
 * @param props - The block's props.
 * @returns The mounted block.
 */
const mountBlock = async (props: { returnPath?: string | null } = {}) => {
  const wrapper = mountClient(ExternalSignIn, { props })
  await waitUntil(() => expect(requestsTo(stub.requests, PROVIDERS).length).toBeGreaterThan(0))
  await new Promise(resolve => setTimeout(resolve, 0))
  await wrapper.vm.$nextTick()
  return wrapper
}

beforeEach(async () => {
  table = {}
  assign = vi.fn()
  vi.stubGlobal('location', { ...window.location, assign })
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  vi.unstubAllGlobals()
  await stub.close()
})

describe('ExternalSignIn', () => {
  it('renders nothing, divider included, without providers', async () => {
    table[`GET ${PROVIDERS}`] = { body: [] }

    const wrapper = await mountBlock()

    expect(wrapper.find('[data-testid="external-sign-in"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="external-sign-in-divider"]').exists()).toBe(false)
  })

  it('renders nothing when the providers cannot be read', async () => {
    table[`GET ${PROVIDERS}`] = { status: 500 }

    const wrapper = await mountBlock()

    expect(wrapper.find('[data-testid="external-sign-in"]').exists()).toBe(false)
  })

  it('shows one button per provider, the icon only for a provider that has one', async () => {
    table[`GET ${PROVIDERS}`] = { body: providers }

    const wrapper = await mountBlock()

    expect(wrapper.find('[data-testid="external-sign-in-divider"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="external-sign-in-acme"]').text()).toContain('client.externalLogin.continueWith')
    expect(wrapper.find('[data-testid="external-sign-in-acme"] img').attributes('src')).toBe('/api/portal/auth/external/acme/icon')
    expect(wrapper.find('[data-testid="external-sign-in-globex"] img').exists()).toBe(false)
  })

  it('starts the sign-in with the return path and hands the browser to the provider', async () => {
    table[`GET ${PROVIDERS}`] = { body: providers }
    table[`POST ${START_ACME}`] = { body: { authorizationUrl: 'https://idp.example/authorize' } }
    const wrapper = await mountBlock({ returnPath: '/client/invoices' })

    await wrapper.find('[data-testid="external-sign-in-acme"]').trigger('click')

    await waitUntil(() => expect(assign).toHaveBeenCalledWith('https://idp.example/authorize'))
    expect(bodyOf(requestsTo(stub.requests, START_ACME)[0])).toEqual({ returnPath: '/client/invoices' })
  })
})
