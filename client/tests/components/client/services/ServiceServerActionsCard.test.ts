/**
 * Unit tests for ServiceServerActionsCard: hidden unless the service is a virtual server, only the
 * actions the service offers, an action taken off when the panel cannot do it, confirmation before
 * the risky actions, the one-time root password, the console window and the usage figures.
 *
 * The real composable, API composable and transport run against a stub server playing the BFF; the
 * assertions are on the requests that reached it.
 *
 * @module tests/components/client/services/ServiceServerActionsCard.test
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceServerActionsCard from '~/components/client/services/ServiceServerActionsCard.vue'
import { bodyOf } from '~/tests/helpers/requestBody'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import type { VirtualServerCapabilities } from '~/types/virtualserver'
import { VirtualServerAction } from '~/types/virtualserver'

/**
 * The BFF path of one resource below service 6's server.
 *
 * @param resource - The resource or action.
 * @returns The path.
 */
const serverPath = (resource: string): string => `/api/portal/client/services/6/server/${resource}`

/** A password the stub issues; the tests look for it on screen and after it should be gone. */
const PASSWORD = 'Sup3r-Secret-Pw'

/** A console address the stub issues. */
const CONSOLE_URL = 'https://console.example.test/one-time-ticket'

/** Everything on offer. */
const ALL_ON: VirtualServerCapabilities = { isVirtualServer: true, actions: Object.values(VirtualServerAction) }

/**
 * Everything on offer but the given actions.
 *
 * @param left - The actions not offered.
 * @returns The capabilities.
 */
const allBut = (...left: VirtualServerAction[]): VirtualServerCapabilities =>
  ({ isVirtualServer: true, actions: ALL_ON.actions.filter(action => !left.includes(action)) })

/** A reading with every figure. */
const USAGE = {
  state: 'Running',
  cpuPercent: 12,
  memoryUsedBytes: 512 * 1024 ** 2,
  memoryLimitBytes: 2 * 1024 ** 3,
  diskUsedBytes: 10 * 1024 ** 3,
  diskLimitBytes: 40 * 1024 ** 3,
  bandwidthUsedBytes: 1024 ** 3,
  bandwidthLimitBytes: 4 * 1024 ** 3,
  readAt: '2030-01-01T00:00:00Z'
}

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test; a test changes them before it mounts. */
let table: StubRouteTable

/** The window opener spy. */
let open: ReturnType<typeof vi.spyOn>

/**
 * Mounts the card for service 6 and waits until what it reads has settled.
 *
 * @param capabilities - What the stub says the service offers.
 * @returns The mounted card.
 */
const mountCard = async (capabilities: VirtualServerCapabilities = ALL_ON): Promise<ReturnType<typeof mountClient>> => {
  table[`GET ${serverPath('capabilities')}`] = { body: capabilities }
  const wrapper = mountClient(ServiceServerActionsCard, { props: { serviceId: '6' } })
  await waitUntil(() => expect(requestsTo(stub.requests, serverPath('capabilities')).length).toBeGreaterThanOrEqual(1))
  if (capabilities.actions.includes(VirtualServerAction.Usage)) {
    await waitUntil(() => expect(requestsTo(stub.requests, serverPath('usage')).length).toBeGreaterThanOrEqual(1))
  }
  if (capabilities.actions.includes(VirtualServerAction.Rebuild)) {
    await waitUntil(() => expect(requestsTo(stub.requests, serverPath('images')).length).toBeGreaterThanOrEqual(1))
  }
  // Let the reads' answers render.
  await waitUntil(() => expect(wrapper.vm.$el.nodeType).toBeDefined())
  await wrapper.vm.$nextTick()
  await new Promise((resolve) => setTimeout(resolve, 20))
  return wrapper
}

/**
 * Whether the card shows an element.
 *
 * @param wrapper - The mounted card.
 * @param testid - The element's test id.
 * @returns True when it is in the card.
 */
const has = (wrapper: ReturnType<typeof mountClient>, testid: string): boolean => wrapper.find(`[data-testid="${testid}"]`).exists()

/**
 * Presses one of the card's controls.
 *
 * @param wrapper - The mounted card.
 * @param testid - The control's test id.
 * @returns Resolves once the press has been handled.
 */
const press = async (wrapper: ReturnType<typeof mountClient>, testid: string): Promise<void> => {
  await wrapper.find(`[data-testid="${testid}"]`).trigger('click')
}

/**
 * Picks the image of a rebuild.
 *
 * @param wrapper - The mounted card.
 * @param imageId - The id of the image.
 * @returns Resolves once the choice has been handled.
 */
const pickImage = async (wrapper: ReturnType<typeof mountClient>, imageId: string): Promise<void> => {
  await press(wrapper, 'server-rebuild-image')
  await press(wrapper, `ui-select-option-${imageId}`)
}

beforeEach(async () => {
  table = {
    [`GET ${serverPath('usage')}`]: { body: USAGE },
    [`GET ${serverPath('images')}`]: { body: [{ id: 'img-1', name: 'Debian 12' }, { id: 'img-2', name: 'Ubuntu 24.04' }] }
  }
  stub = await startTransport(routeTable(table))
  open = vi.spyOn(window, 'open').mockReturnValue(null)
})

afterEach(async () => {
  open.mockRestore()
  await stub.close()
})

describe('ServiceServerActionsCard', () => {
  it('draws nothing for a service that is not a virtual server and asks for nothing else', async () => {
    const wrapper = await mountCard({ isVirtualServer: false, actions: [] })

    expect(has(wrapper, 'service-server-actions')).toBe(false)
    expect(requestsTo(stub.requests, serverPath('usage'))).toHaveLength(0)
    expect(requestsTo(stub.requests, serverPath('images'))).toHaveLength(0)
  })

  it('draws nothing when the capabilities cannot be read', async () => {
    table[`GET ${serverPath('capabilities')}`] = { status: 502, body: { detail: 'Down.' } }
    const wrapper = mountClient(ServiceServerActionsCard, { props: { serviceId: '6' } })
    await waitUntil(() => expect(requestsTo(stub.requests, serverPath('capabilities')).length).toBeGreaterThanOrEqual(1))
    await new Promise((resolve) => setTimeout(resolve, 20))

    expect(has(wrapper, 'service-server-actions')).toBe(false)
  })

  it('offers every action the service allows', async () => {
    const wrapper = await mountCard()

    for (const testid of ['server-action-start', 'server-action-stop', 'server-action-reboot', 'server-action-force-power-off', 'server-action-rebuild', 'server-action-root-password', 'server-action-console']) {
      expect(has(wrapper, testid)).toBe(true)
    }
  })

  it('offers only the actions the service allows', async () => {
    const wrapper = await mountCard(allBut(VirtualServerAction.Stop, VirtualServerAction.Rebuild, VirtualServerAction.Console))

    expect(has(wrapper, 'server-action-stop')).toBe(false)
    expect(has(wrapper, 'server-rebuild')).toBe(false)
    expect(has(wrapper, 'server-action-console')).toBe(false)
    expect(has(wrapper, 'server-action-start')).toBe(true)
    expect(has(wrapper, 'server-action-reboot')).toBe(true)
  })

  it('hides the forced power off when the backend does not offer it', async () => {
    const wrapper = await mountCard(allBut(VirtualServerAction.ForcePowerOff))

    expect(has(wrapper, 'server-action-force-power-off')).toBe(false)
    expect(has(wrapper, 'server-action-stop')).toBe(true)
  })

  it('starts the server at once, with no body', async () => {
    table[`POST ${serverPath('start')}`] = { status: 204 }
    const wrapper = await mountCard()

    await press(wrapper, 'server-action-start')

    await waitUntil(() => expect(requestsTo(stub.requests, serverPath('start'))).toHaveLength(1))
    expect(requestsTo(stub.requests, serverPath('start'))[0]?.body).toBe('')
  })

  it.each([
    ['server-action-stop', 'stop', 'client.services.serverActions.confirm.stop.title'],
    ['server-action-reboot', 'reboot', 'client.services.serverActions.confirm.reboot.title'],
    ['server-action-force-power-off', 'force-power-off', 'client.services.serverActions.confirm.forcePowerOff.title'],
    ['server-action-root-password', 'root-password', 'client.services.serverActions.confirm.resetRootPassword.title']
  ])('asks before %s and sends nothing until it is confirmed', async (testid, resource, title) => {
    table[`POST ${serverPath(resource)}`] = { body: { password: PASSWORD } }
    const wrapper = await mountCard()

    await press(wrapper, testid)

    expect(wrapper.find('[data-testid="ui-confirm-dialog"]').text()).toContain(title)
    expect(requestsTo(stub.requests, serverPath(resource))).toHaveLength(0)

    await press(wrapper, 'ui-confirm-confirm')

    await waitUntil(() => expect(requestsTo(stub.requests, serverPath(resource))).toHaveLength(1))
  })

  it('sends nothing when the confirmation is cancelled', async () => {
    const wrapper = await mountCard()

    await press(wrapper, 'server-action-stop')
    await press(wrapper, 'ui-confirm-cancel')

    expect(has(wrapper, 'ui-confirm-dialog')).toBe(false)
    expect(requestsTo(stub.requests, serverPath('stop'))).toHaveLength(0)
  })

  it('offers a rebuild only once an image is chosen, asks, and then sends the image', async () => {
    table[`POST ${serverPath('rebuild')}`] = { body: { password: PASSWORD } }
    const wrapper = await mountCard()
    expect(wrapper.find('[data-testid="server-action-rebuild"]').attributes('disabled')).toBeDefined()

    await pickImage(wrapper, 'img-2')
    expect(wrapper.find('[data-testid="server-action-rebuild"]').attributes('disabled')).toBeUndefined()
    await press(wrapper, 'server-action-rebuild')

    expect(has(wrapper, 'ui-confirm-dialog')).toBe(true)
    expect(requestsTo(stub.requests, serverPath('rebuild'))).toHaveLength(0)
    await press(wrapper, 'ui-confirm-confirm')

    await waitUntil(() => expect(requestsTo(stub.requests, serverPath('rebuild'))).toHaveLength(1))
    expect(bodyOf(requestsTo(stub.requests, serverPath('rebuild'))[0])).toEqual({ imageId: 'img-2' })
  })

  it('takes an action off for good once the panel says it cannot do it', async () => {
    table[`POST ${serverPath('reboot')}`] = { status: 409, body: { type: 'PANEL_OPERATION_NOT_SUPPORTED', detail: 'The panel cannot do this.' } }
    const wrapper = await mountCard()

    await press(wrapper, 'server-action-reboot')
    await press(wrapper, 'ui-confirm-confirm')

    await waitUntil(() => expect(has(wrapper, 'server-action-reboot')).toBe(false))
    expect(has(wrapper, 'server-action-stop')).toBe(true)
    expect(has(wrapper, 'server-actions-error')).toBe(false)
  })

  it('shows the API sentence when an action is refused', async () => {
    table[`POST ${serverPath('start')}`] = { status: 502, body: { type: 'VIRTUAL_SERVER_ACTION_UPSTREAM_FAILED', detail: 'The provider is down.' } }
    const wrapper = await mountCard()

    await press(wrapper, 'server-action-start')

    await waitUntil(() => expect(wrapper.find('[data-testid="server-actions-error"]').text()).toContain('The provider is down.'))
    expect(has(wrapper, 'server-action-start')).toBe(true)
  })

  it('shows the new root password once, with a copy button, and removes it when dismissed', async () => {
    table[`POST ${serverPath('root-password')}`] = { body: { password: PASSWORD } }
    const wrapper = await mountCard()
    expect(has(wrapper, 'server-root-password-box')).toBe(false)

    await press(wrapper, 'server-action-root-password')
    await press(wrapper, 'ui-confirm-confirm')

    await waitUntil(() => expect(has(wrapper, 'server-root-password-box')).toBe(true))
    expect(wrapper.find('[data-testid="server-root-password"]').text()).toBe(PASSWORD)
    expect(has(wrapper, 'server-root-password-copy')).toBe(true)

    await press(wrapper, 'server-root-password-dismiss')

    expect(has(wrapper, 'server-root-password-box')).toBe(false)
    expect(wrapper.html()).not.toContain(PASSWORD)
  })

  it('shows the password of a rebuild in the same box and keeps it nowhere', async () => {
    table[`POST ${serverPath('rebuild')}`] = { body: { password: PASSWORD } }
    const wrapper = await mountCard()

    await pickImage(wrapper, 'img-1')
    await press(wrapper, 'server-action-rebuild')
    await press(wrapper, 'ui-confirm-confirm')

    await waitUntil(() => expect(wrapper.find('[data-testid="server-root-password"]').text()).toBe(PASSWORD))
    expect(JSON.stringify({ ...window.localStorage })).not.toContain(PASSWORD)
    expect(JSON.stringify({ ...window.sessionStorage })).not.toContain(PASSWORD)
    expect(window.location.href).not.toContain(PASSWORD)
  })

  it('opens the console in a window with no opener and shows no address', async () => {
    table[`POST ${serverPath('console')}`] = { body: { url: CONSOLE_URL, expiresAt: '2030-01-01T00:05:00Z' } }
    const wrapper = await mountCard()

    await press(wrapper, 'server-action-console')

    await waitUntil(() => expect(open).toHaveBeenCalledExactlyOnceWith(CONSOLE_URL, '_blank', 'noopener,noreferrer'))
    expect(wrapper.html()).not.toContain(CONSOLE_URL)
    expect(has(wrapper, 'server-console-endpoint')).toBe(false)
  })

  it('opens no window and shows the endpoint card when the console has no address', async () => {
    table[`POST ${serverPath('console')}`] = {
      body: {
        url: '',
        expiresAt: '2030-01-01T00:05:00Z',
        endpoint: { protocol: 'Vnc', host: 'console.example.test', port: 5901, password: PASSWORD }
      }
    }
    const wrapper = await mountCard()

    await press(wrapper, 'server-action-console')

    await waitUntil(() => expect(has(wrapper, 'server-console-endpoint')).toBe(true))
    expect(open).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="server-console-host"]').text()).toContain('console.example.test')
    expect(wrapper.find('[data-testid="server-console-port"]').text()).toContain('5901')
    // The password is masked until revealed.
    expect(wrapper.find('[data-testid="server-console-password"]').text()).not.toContain(PASSWORD)
    expect(has(wrapper, 'server-console-password-copy')).toBe(true)

    await press(wrapper, 'server-console-endpoint-dismiss')
    expect(has(wrapper, 'server-console-endpoint')).toBe(false)
  })

  it('shows the state and only the figures the provider reported', async () => {
    table[`GET ${serverPath('usage')}`] = { body: { ...USAGE, cpuPercent: null, bandwidthUsedBytes: null, bandwidthLimitBytes: null, memoryLimitBytes: null } }
    const wrapper = await mountCard()

    await waitUntil(() => expect(has(wrapper, 'server-state')).toBe(true))
    expect(wrapper.find('[data-testid="server-state"]').text()).toContain('client.services.serverActions.state.Running')
    const meters = wrapper.findAll('[data-testid="server-meter"]')
    expect(meters).toHaveLength(2)
    // Memory has a use but no allowance: written without a bar. Disk has both.
    expect(meters[0]?.find('[data-testid="ui-progress"]').exists()).toBe(false)
    expect(meters[1]?.find('[data-testid="ui-progress"]').attributes('aria-valuenow')).toBe('25')
  })

  it('shows no usage block for a service whose usage cannot be read', async () => {
    const wrapper = await mountCard(allBut(VirtualServerAction.Usage))

    expect(has(wrapper, 'server-usage')).toBe(false)
  })

  it('shows the sentence of a refused usage reading', async () => {
    table[`GET ${serverPath('usage')}`] = { status: 502, body: { type: 'VIRTUAL_SERVER_ACTION_UPSTREAM_FAILED', detail: 'No reading.' } }
    const wrapper = await mountCard()

    await waitUntil(() => expect(wrapper.find('[data-testid="server-usage-error"]').text()).toContain('No reading.'))
  })
})
