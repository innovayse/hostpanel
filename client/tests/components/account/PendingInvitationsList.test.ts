/**
 * Unit tests for PendingInvitationsList: the rows, resend and the confirmed cancel. The account store, the client API
 * composable and the transport run for real against a stub BFF.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mountAccount } from '~/tests/helpers/mountAccount'
import PendingInvitationsList from '~/components/account/PendingInvitationsList.vue'
import { invitationPath } from '~/tests/helpers/accountPaths'
import { routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import { HttpMethod } from '~/types/httpmethod'
import type { PendingInvitation } from '~/types/pendinginvitation'

/** One live and one expired invitation. */
const invitations: PendingInvitation[] = [
  { id: 1, email: 'live@example.com', firstName: 'A', lastName: 'B', permissions: 8191, createdAt: '2026-01-01T00:00:00Z', expiresAt: '2026-01-08T00:00:00Z', isExpired: false },
  { id: 2, email: 'old@example.com', firstName: 'C', lastName: 'D', permissions: 4, createdAt: '2025-01-01T00:00:00Z', expiresAt: '2025-01-08T00:00:00Z', isExpired: true }
]

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`; each test fills the ones it needs. */
let table: StubRouteTable

beforeEach(async () => {
  table = {}
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  vi.unstubAllGlobals()
  await stub.close()
})

describe('PendingInvitationsList', () => {
  it('lists the invited addresses with their permissions and marks the expired one', () => {
    const wrapper = mountAccount(PendingInvitationsList, { props: { invitations, loading: false } })

    expect(wrapper.find('[data-testid="account-invitation-1"]').text()).toContain('client.users.permAll')
    expect(wrapper.find('[data-testid="account-invitation-1"]').text()).not.toContain('client.users.expired')
    expect(wrapper.find('[data-testid="account-invitation-2"]').text()).toContain('client.users.permProducts')
    expect(wrapper.find('[data-testid="account-invitation-2"]').text()).toContain('client.users.expired')
  })

  it('resends from the row menu and asks for a fresh list', async () => {
    table[`${HttpMethod.Post} ${invitationPath(1)}/resend`] = { body: {} }
    const wrapper = mountAccount(PendingInvitationsList, { props: { invitations, loading: false } })

    await wrapper.find('[data-testid="account-invitation-actions-1"]').trigger('click')
    await wrapper.find('[data-testid="account-invitation-actions-1-resend"]').trigger('click')

    await waitUntil(() => expect(wrapper.emitted('changed')).toHaveLength(1))
    expect(wrapper.find('[data-testid="account-invitation-resent"]').exists()).toBe(true)
  })

  it('does not cancel before the confirmation', async () => {
    const wrapper = mountAccount(PendingInvitationsList, { props: { invitations, loading: false } })

    await wrapper.find('[data-testid="account-invitation-actions-1"]').trigger('click')
    await wrapper.find('[data-testid="account-invitation-actions-1-cancel"]').trigger('click')

    expect(stub.requests).toHaveLength(0)
  })
})
