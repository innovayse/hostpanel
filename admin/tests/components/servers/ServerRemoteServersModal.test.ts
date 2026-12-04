/**
 * Unit tests for the read-only dialog of a platform's servers: the rows with their link state, the empty state, the neutral
 * "not supported" state for a platform that cannot list and for a server no virtual server plugin serves, and a real failure.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import ServerRemoteServersModal from '@/components/servers/ServerRemoteServersModal.vue'
import type { VirtualServerReconciliationRowDto } from '@/types/server'
import { VirtualServerLinkState, VirtualServerRemoteStatus } from '@/types/serverenums'
import { callOf, json, problem, stubFetch } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { stubRouteTable } from '../../helpers/routes'

/** One server of each state. */
const ROWS: VirtualServerReconciliationRowDto[] = [
  { state: VirtualServerLinkState.Linked, provisioningRef: 'vm-1', name: 'web-1', status: VirtualServerRemoteStatus.Active, plan: 'Small', serviceId: 5 },
  { state: VirtualServerLinkState.Unlinked, provisioningRef: 'vm-2', name: 'stray', status: VirtualServerRemoteStatus.Suspended, plan: null, serviceId: null },
  { state: VirtualServerLinkState.ServiceMissing, provisioningRef: 'vm-3', name: null, status: null, plan: null, serviceId: 9 },
]

/**
 * Mounts the dialog for server 4 and waits for its read.
 *
 * @returns The mounted dialog.
 */
const mountDialog = async (): Promise<ReturnType<typeof mountWithApp>> => {
  const wrapper = mountWithApp(ServerRemoteServersModal, { props: { serverId: 4, serverName: 'cloud1' } })
  await flushPromises()
  return wrapper
}

/**
 * Builds a refusal with the machine-readable code the dialog branches on.
 *
 * @param code - The error code the API answers in `type`.
 * @returns The 409 response.
 */
const refused = (code: string): Response => json({ type: code, title: 'Refused', status: 409, detail: 'Cannot.' }, 409)

describe('ServerRemoteServersModal', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('reads the platform servers of its server and marks each as linked, unlinked or missing', async () => {
    const mock = stubFetch(json(ROWS))
    const wrapper = await mountDialog()

    expect(callOf(mock).url).toBe('/api/admin/servers/4/virtual-server/remote-servers')
    expect(wrapper.get('h2').text()).toBe('Servers of cloud1')
    expect(wrapper.get('[data-testid="server-remote-state-vm-1"]').text()).toBe('Linked')
    expect(wrapper.get('[data-testid="server-remote-state-vm-2"]').text()).toBe('Not linked to a service')
    expect(wrapper.get('[data-testid="server-remote-state-vm-3"]').text()).toBe('Missing on the platform')
    expect(wrapper.get('[data-testid="server-remote-row-vm-1"]').text()).toContain('Service #5')
    expect(wrapper.get('[data-testid="server-remote-row-vm-1"]').text()).toContain('Small')
    expect(wrapper.get('[data-testid="server-remote-row-vm-2"]').text()).toContain('Suspended')
    expect(wrapper.get('[data-testid="server-remote-row-vm-3"]').text()).toContain('vm-3')
  })

  it('shows the display name of a server\'s plan, and the plan as listed when the platform gives none', async () => {
    stubRouteTable({
      'GET /admin/servers/4/virtual-server/remote-servers': () => json([
        { ...ROWS[0], plan: 'plan-17' },
        { ...ROWS[1], plan: 'plan-99' },
      ]),
      'GET /admin/servers/4/virtual-server/plans': () => json([
        { name: 'plan-17', displayName: 'Small', cpuCores: null, memoryBytes: null, diskBytes: null },
        { name: 'plan-99', displayName: null, cpuCores: null, memoryBytes: null, diskBytes: null },
      ]),
      'GET /admin/servers/4/virtual-server/images': () => json([]),
    })
    const wrapper = await mountDialog()

    expect(wrapper.get('[data-testid="server-remote-row-vm-1"]').text()).toContain('Small')
    expect(wrapper.get('[data-testid="server-remote-row-vm-1"]').text()).not.toContain('plan-17')
    expect(wrapper.get('[data-testid="server-remote-row-vm-2"]').text()).toContain('plan-99')
  })

  it('draws a loader until the platform answers', async () => {
    stubFetch(json(ROWS))
    const wrapper = mountWithApp(ServerRemoteServersModal, { props: { serverId: 4, serverName: 'cloud1' } })

    expect(wrapper.get('[data-testid="server-remote-body"]').attributes('aria-busy')).toBe('true')
    expect(wrapper.find('[data-testid="server-remote-loading"]').exists()).toBe(true)
    await flushPromises()
    expect(wrapper.find('[data-testid="server-remote-loading"]').exists()).toBe(false)
  })

  it('says so when the platform holds nothing and no service points at it', async () => {
    stubFetch(json([]))
    const wrapper = await mountDialog()

    expect(wrapper.find('[data-testid="server-remote-empty"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="server-remote-table"]').exists()).toBe(false)
  })

  it.each(['PANEL_OPERATION_NOT_SUPPORTED', 'SERVER_NOT_VIRTUAL_SERVER'])('shows a neutral not-supported state, not an error, for %s', async (code) => {
    stubFetch(refused(code))
    const wrapper = await mountDialog()

    expect(wrapper.find('[data-testid="server-remote-unsupported"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="server-remote-error"]').exists()).toBe(false)
  })

  it('shows the API sentence when the read fails for any other reason', async () => {
    stubFetch(problem('The platform is down.', 502))
    const wrapper = await mountDialog()

    expect(wrapper.get('[data-testid="server-remote-error"]').text()).toContain('The platform is down.')
    expect(wrapper.find('[data-testid="server-remote-unsupported"]').exists()).toBe(false)
  })
})
