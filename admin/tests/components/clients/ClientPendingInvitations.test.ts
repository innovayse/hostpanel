/**
 * Mount tests for ClientPendingInvitations: it draws nothing without invitations, lists them, and asks before cancelling.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import ClientPendingInvitations from '@/components/clients/ClientPendingInvitations.vue'
import { json } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { stubRoutes } from '../../helpers/routes'

/** A pending invitation of client 7. */
const invitation = {
  id: 4,
  email: 'ada@example.com',
  firstName: 'Ada',
  lastName: 'Byron',
  permissions: 8191,
  createdAt: '2026-01-01T00:00:00Z',
  expiresAt: '2026-01-08T00:00:00Z',
  isExpired: true,
}

/**
 * Mounts the block for client 7 and waits for its load.
 *
 * @returns The wrapper.
 */
const mountBlock = async () => {
  const wrapper = mountWithApp(ClientPendingInvitations, { props: { clientId: '7' } })
  await flushPromises()
  return wrapper
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('ClientPendingInvitations', () => {
  it('draws nothing without invitations', async () => {
    stubRoutes({ 'GET /api/clients/7/users/invitations': () => json([]) })
    const wrapper = await mountBlock()

    expect(wrapper.find('[data-testid="client-invitations-table"]').exists()).toBe(false)
  })

  it('lists an invitation and cancels only after the confirmation', async () => {
    const mock = stubRoutes({
      'DELETE /api/clients/7/users/invitations/4': () => new Response(null, { status: 204 }),
      'GET /api/clients/7/users/invitations': () => json([invitation]),
    })
    const wrapper = await mountBlock()

    expect(wrapper.get('[data-testid="client-invitations-table"]').text()).toContain('ada@example.com')
    await wrapper.get('[data-testid="client-invitations-actions-4"]').trigger('click')
    await wrapper.get('[data-testid="client-invitations-cancel-4"]').trigger('click')
    expect(mock.mock.calls.some(([, init]) => (init as RequestInit | undefined)?.method === 'DELETE')).toBe(false)
    await wrapper.get('[data-testid="dialog-confirm"]').trigger('click')
    await flushPromises()

    expect(wrapper.emitted('notice')).toHaveLength(1)
  })
})
