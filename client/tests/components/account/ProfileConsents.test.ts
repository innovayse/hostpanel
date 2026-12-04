/**
 * Unit tests for ProfileConsents: hidden when nothing is offered, a disabled phone switch without a
 * number, and a switch that saves by itself and updates its timestamp. The real composable and
 * transport run against a stub BFF.
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mountAccount } from '~/tests/helpers/mountAccount'
import ProfileConsents from '~/components/account/ProfileConsents.vue'
import { bodyOf } from '~/tests/helpers/requestBody'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import type { NotificationConsent } from '~/types/notificationconsent'
import { NotificationAddressKind } from '~/types/notificationaddresskind'

/** The consents path on the BFF. */
const CONSENTS_PATH = '/api/portal/client/notification-consents'

/**
 * Builds a consent.
 *
 * @param overrides - Members that differ from "offered, has an address, never asked".
 * @returns The consent.
 */
const consent = (overrides: Partial<NotificationConsent> = {}): NotificationConsent => ({
  addressKind: NotificationAddressKind.Phone,
  offered: true,
  hasAddress: true,
  granted: false,
  grantedAt: null,
  revokedAt: null,
  addressChangedAt: null,
  ...overrides
})

/** The stub playing the BFF. */
let stub: StubServer

/** What the stub answers a read with. */
let stored: NotificationConsent[]

beforeEach(async () => {
  stored = []
  stub = await startTransport(() => ({ body: stored }))
})

afterEach(async () => {
  await stub.close()
})

/**
 * Mounts the block and waits for the first read to finish.
 *
 * @returns The wrapper.
 */
const mountLoaded = async () => {
  const wrapper = mountAccount(ProfileConsents)
  await waitUntil(() => expect(stub.requests.length).toBeGreaterThan(0))
  await new Promise(resolve => setTimeout(resolve, 0))
  await wrapper.vm.$nextTick()
  return wrapper
}

describe('ProfileConsents', () => {
  it('is hidden when no kind is offered', async () => {
    stored = [consent({ offered: false }), consent({ addressKind: NotificationAddressKind.Email, offered: false })]

    const wrapper = await mountLoaded()

    expect(wrapper.find('[data-testid="account-consents"]').exists()).toBe(false)
  })

  it('shows only the offered kinds, with the opt-out wording', async () => {
    stored = [consent(), consent({ addressKind: NotificationAddressKind.Email, offered: false })]

    const wrapper = await mountLoaded()

    await waitUntil(() => expect(wrapper.find('[data-testid="account-consents"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="account-consent-Phone"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="account-consent-Email"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="account-consents-optout"]').text()).toContain('client.profile.consents.optOutNow')
  })

  it('shows the phone switch disabled with a hint when there is no number', async () => {
    stored = [consent({ hasAddress: false })]

    const wrapper = await mountLoaded()

    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').attributes('disabled')).toBeDefined()
    expect(wrapper.find('[data-testid="account-consent-hint-Phone"]').text()).toContain('client.profile.consents.noPhone')
  })

  it('keeps a switch that is on usable without an address, so it can be turned off', async () => {
    stored = [consent({ hasAddress: false, granted: true, grantedAt: '2026-03-01T10:00:00Z' })]

    const wrapper = await mountLoaded()

    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').attributes('disabled')).toBeUndefined()
    expect(wrapper.find('[data-testid="account-consent-hint-Phone"]').exists()).toBe(true)
  })

  it('saves a toggle at once with its own request and shows the new timestamp', async () => {
    stored = [consent()]
    const wrapper = await mountLoaded()
    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="account-consent-when-Phone"]').exists()).toBe(false)

    stored = [consent({ granted: true, grantedAt: '2026-03-01T10:00:00Z' })]
    await wrapper.find('[data-testid="account-consent-toggle-Phone"]').trigger('click')

    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-saved-Phone"]').exists()).toBe(true))
    const put = stub.requests.find(request => request.method === 'PUT')
    expect(put?.url).toBe(CONSENTS_PATH)
    expect(bodyOf(put)).toEqual({ addressKind: 'Phone', granted: true })
    expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').attributes('aria-checked')).toBe('true')
    expect(wrapper.find('[data-testid="account-consent-when-Phone"]').text()).toContain('client.profile.consents.grantedOn')
  })

  it('shows when consent was withdrawn after a switch off', async () => {
    stored = [consent({ granted: true, grantedAt: '2026-03-01T10:00:00Z' })]
    const wrapper = await mountLoaded()
    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').exists()).toBe(true))

    stored = [consent({ granted: false, grantedAt: '2026-03-01T10:00:00Z', revokedAt: '2026-03-02T09:00:00Z' })]
    await wrapper.find('[data-testid="account-consent-toggle-Phone"]').trigger('click')

    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-when-Phone"]').text()).toContain('client.profile.consents.revokedOn'))
    expect(bodyOf(stub.requests.find(request => request.method === 'PUT'))).toEqual({ addressKind: 'Phone', granted: false })
  })

  it('says the consent was turned off because the address changed', async () => {
    stored = [consent({
      granted: false,
      grantedAt: '2026-03-01T10:00:00Z',
      revokedAt: '2026-03-02T09:00:00Z',
      addressChangedAt: '2026-03-02T09:00:00Z'
    })]

    const wrapper = await mountLoaded()

    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-when-Phone"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="account-consent-when-Phone"]').text()).toContain('client.profile.consents.phoneChanged')
    expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').attributes('aria-checked')).toBe('false')
    expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').attributes('disabled')).toBeUndefined()
  })

  it('leaves the switch where it was and says so when the save is refused', async () => {
    stored = [consent()]
    const wrapper = await mountLoaded()
    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').exists()).toBe(true))

    stub.respondWith(() => ({ status: 400, body: { type: 'VALIDATION_ERROR', detail: 'Refused.' } }))
    await wrapper.find('[data-testid="account-consent-toggle-Phone"]').trigger('click')

    await waitUntil(() => expect(wrapper.find('[data-testid="account-consent-failed-Phone"]').exists()).toBe(true))
    expect(wrapper.find('[data-testid="account-consent-toggle-Phone"]').attributes('aria-checked')).toBe('false')
  })
})
