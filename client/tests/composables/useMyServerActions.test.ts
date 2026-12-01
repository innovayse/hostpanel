/**
 * Tests for `composables/useMyServerActions.ts`: the reads, the actions with their in-flight flag,
 * the action taken off when the panel cannot do it, and the one-time root password that must not
 * survive its owner.
 *
 * Nothing of our own is replaced: the real API composable and transport run against a stub server
 * playing the BFF; only `window.open` is a spy, since a test browser opens nothing.
 *
 * @module tests/composables/useMyServerActions.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { effectScope } from 'vue'
import type { EffectScope } from 'vue'
import { useMyServerActions } from '~/composables/useMyServerActions'
import { ActionOutcome } from '~/types/actionoutcome'
import { VirtualServerAction } from '~/types/virtualserver'
import type { VirtualServerCapabilities } from '~/types/virtualserver'
import { bodyOf } from '~/tests/helpers/requestBody'
import { heldReply, requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { HttpMethod } from '~/types/httpmethod'
import { waitUntil } from '~/tests/helpers/waitUntil'

/** The BFF path of one resource below service 6's server. */
const serverPath = (resource: string): string => `/api/portal/client/services/6/server/${resource}`

/** A password the stub issues; a test looks for it where it must not be. */
const PASSWORD = 'Sup3r-Secret-Pw'

/** A console address the stub issues; a test looks for it where it must not be. */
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

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

/** The scope the composable runs in, as a component's setup would give it. */
let scope: EffectScope

/** The window opener spy. */
let open: ReturnType<typeof vi.spyOn>

/**
 * Creates the composable inside the test's scope.
 *
 * @param capabilities - What the stub says the service offers.
 * @returns The composable, with its capabilities already read.
 */
const create = async (capabilities: VirtualServerCapabilities = ALL_ON): Promise<ReturnType<typeof useMyServerActions>> => {
  table[`GET ${serverPath('capabilities')}`] = { body: capabilities }
  const server = scope.run(() => useMyServerActions('6'))!
  await server.loadCapabilities()
  return server
}

beforeEach(async () => {
  table = {}
  stub = await startTransport(routeTable(table))
  scope = effectScope()
  open = vi.spyOn(window, 'open').mockReturnValue(null)
})

afterEach(async () => {
  scope.stop()
  open.mockRestore()
  await stub.close()
})

describe('useMyServerActions', () => {
  describe('what is on offer', () => {
    it('offers exactly what the capabilities allow', async () => {
      const server = await create(allBut(VirtualServerAction.Stop, VirtualServerAction.Console))

      expect(server.isVirtualServer.value).toBe(true)
      expect(server.offered.value).toEqual({
        [VirtualServerAction.Start]: true,
        [VirtualServerAction.Stop]: false,
        [VirtualServerAction.Reboot]: true,
        [VirtualServerAction.Rebuild]: true,
        [VirtualServerAction.ResetRootPassword]: true,
        [VirtualServerAction.Console]: false,
        [VirtualServerAction.Usage]: true
      })
    })

    it('offers nothing for a service that is not a virtual server', async () => {
      const server = await create({ ...ALL_ON, isVirtualServer: false })

      expect(server.isVirtualServer.value).toBe(false)
      expect(Object.values(server.offered.value).some(Boolean)).toBe(false)
    })

    it('offers nothing when the capabilities cannot be read', async () => {
      table[`GET ${serverPath('capabilities')}`] = { status: 502, body: { detail: 'Down.' } }
      const server = scope.run(() => useMyServerActions('6'))!

      await server.loadCapabilities()

      expect(server.isVirtualServer.value).toBe(false)
      expect(Object.values(server.offered.value).some(Boolean)).toBe(false)
    })
  })

  describe('usage and images', () => {
    it('reads the usage only when the service allows it', async () => {
      const server = await create(allBut(VirtualServerAction.Usage))

      await server.loadUsage()

      expect(requestsTo(stub.requests, serverPath('usage'))).toHaveLength(0)
      expect(server.usage.value).toBeNull()
    })

    it('keeps the reading, and the sentence when it is refused', async () => {
      const server = await create()
      table[`GET ${serverPath('usage')}`] = { body: { state: 'Running', cpuPercent: 5, readAt: '2030-01-01T00:00:00Z' } }
      await server.loadUsage()
      expect(server.usage.value?.state).toBe('Running')

      table[`GET ${serverPath('usage')}`] = { status: 502, body: { type: 'VIRTUAL_SERVER_ACTION_UPSTREAM_FAILED', detail: 'The provider did not answer.' } }
      await server.loadUsage()

      expect(server.usageError.value).toBe('The provider did not answer.')
    })

    it('lists the images only for a service that can be rebuilt', async () => {
      table[`GET ${serverPath('images')}`] = { body: [{ id: 'img-1', name: 'Debian 12' }] }
      const noRebuild = await create(allBut(VirtualServerAction.Rebuild))
      await noRebuild.loadImages()
      expect(requestsTo(stub.requests, serverPath('images'))).toHaveLength(0)

      const server = await create()
      await server.loadImages()

      expect(server.images.value).toEqual([{ id: 'img-1', name: 'Debian 12' }])
    })
  })

  describe('power actions', () => {
    it.each([
      [VirtualServerAction.Start, (s: ReturnType<typeof useMyServerActions>) => s.start()],
      [VirtualServerAction.Stop, (s: ReturnType<typeof useMyServerActions>) => s.stop()],
      [VirtualServerAction.Reboot, (s: ReturnType<typeof useMyServerActions>) => s.reboot()]
    ])('posts %s with no body and reads the usage again', async (action, run) => {
      const server = await create()
      table[`POST ${serverPath(action)}`] = { status: 204 }
      table[`GET ${serverPath('usage')}`] = { body: { state: 'Stopped', readAt: '2030-01-01T00:00:00Z' } }

      const outcome = await run(server)

      expect(outcome).toBe(ActionOutcome.Succeeded)
      const sent = requestsTo(stub.requests, serverPath(action))
      expect(sent).toHaveLength(1)
      expect(sent[0]?.method).toBe(HttpMethod.Post)
      expect(sent[0]?.body).toBe('')
      expect(requestsTo(stub.requests, serverPath('usage'))).toHaveLength(1)
      expect(server.usage.value?.state).toBe('Stopped')
    })

    it('flags only the action in flight and starts no second one meanwhile', async () => {
      const server = await create()
      const held = heldReply()
      table[`POST ${serverPath('reboot')}`] = held.reply
      table[`POST ${serverPath('stop')}`] = { status: 204 }
      table[`GET ${serverPath('usage')}`] = { body: { state: 'Running', readAt: '2030-01-01T00:00:00Z' } }

      const rebooting = server.reboot()
      await waitUntil(() => expect(held.waiting()).toBe(1))
      expect(server.running.value).toBe(VirtualServerAction.Reboot)

      expect(await server.stop()).toBe(ActionOutcome.Failed)
      expect(requestsTo(stub.requests, serverPath('stop'))).toHaveLength(0)

      held.release({ status: 204 })
      expect(await rebooting).toBe(ActionOutcome.Succeeded)
      expect(server.running.value).toBeNull()
    })

    it('shows the API sentence of a refusal and clears it on the next attempt', async () => {
      const server = await create()
      table[`POST ${serverPath('start')}`] = { status: 502, body: { type: 'VIRTUAL_SERVER_ACTION_UPSTREAM_FAILED', detail: 'The provider is down.' } }

      expect(await server.start()).toBe(ActionOutcome.Failed)
      expect(server.error.value).toBe('The provider is down.')
      expect(server.offered.value[VirtualServerAction.Start]).toBe(true)

      table[`POST ${serverPath('start')}`] = { status: 204 }
      await server.start()

      expect(server.error.value).toBe('')
    })

    it('takes an action off once the panel says it cannot do it, and only that one', async () => {
      const server = await create()
      table[`POST ${serverPath('reboot')}`] = { status: 409, body: { type: 'PANEL_OPERATION_NOT_SUPPORTED', detail: 'The panel cannot do this.' } }

      expect(await server.reboot()).toBe(ActionOutcome.Failed)

      expect(server.offered.value[VirtualServerAction.Reboot]).toBe(false)
      expect(server.offered.value[VirtualServerAction.Stop]).toBe(true)
      expect(server.error.value).toBe('')
      expect(server.running.value).toBeNull()
    })
  })

  describe('the one-time root password', () => {
    it('keeps the password of a rebuild for one showing and sends only the image id', async () => {
      const server = await create()
      table[`POST ${serverPath('rebuild')}`] = { body: { password: PASSWORD } }
      table[`GET ${serverPath('usage')}`] = { body: { state: 'Provisioning', readAt: '2030-01-01T00:00:00Z' } }

      expect(await server.rebuild('img-1')).toBe(ActionOutcome.Succeeded)

      expect(bodyOf(requestsTo(stub.requests, serverPath('rebuild'))[0])).toEqual({ imageId: 'img-1' })
      expect(server.rootPassword.value).toBe(PASSWORD)
      expect(server.usage.value?.state).toBe('Provisioning')
    })

    it('keeps the password of a reset until it is dismissed', async () => {
      const server = await create()
      table[`POST ${serverPath('root-password')}`] = { body: { password: PASSWORD } }

      await server.resetRootPassword()
      expect(server.rootPassword.value).toBe(PASSWORD)

      server.dismissRootPassword()

      expect(server.rootPassword.value).toBeNull()
    })

    it('keeps no password after a refusal', async () => {
      const server = await create()
      table[`POST ${serverPath('rebuild')}`] = { status: 409, body: { type: 'VIRTUAL_SERVER_IMAGE_UNKNOWN', detail: 'Unknown image.' } }

      expect(await server.rebuild('nope')).toBe(ActionOutcome.Failed)

      expect(server.rootPassword.value).toBeNull()
      expect(server.error.value).toBe('Unknown image.')
    })

    it('forgets the password when its owner goes away', async () => {
      const server = await create()
      table[`POST ${serverPath('root-password')}`] = { body: { password: PASSWORD } }
      await server.resetRootPassword()

      scope.stop()

      expect(server.rootPassword.value).toBeNull()
    })

    it('drops an answer that arrives after its owner went away', async () => {
      const server = await create()
      const held = heldReply()
      table[`POST ${serverPath('root-password')}`] = held.reply
      const resetting = server.resetRootPassword()
      await waitUntil(() => expect(held.waiting()).toBe(1))

      scope.stop()
      held.release({ body: { password: PASSWORD } })
      await resetting

      expect(server.rootPassword.value).toBeNull()
    })

    it('writes the password nowhere a page could read it back', async () => {
      const server = await create()
      table[`POST ${serverPath('root-password')}`] = { body: { password: PASSWORD } }
      const logs = [vi.spyOn(console, 'log'), vi.spyOn(console, 'info'), vi.spyOn(console, 'warn'), vi.spyOn(console, 'error')]

      await server.resetRootPassword()

      expect(JSON.stringify({ ...window.localStorage })).not.toContain(PASSWORD)
      expect(JSON.stringify({ ...window.sessionStorage })).not.toContain(PASSWORD)
      expect(window.location.href).not.toContain(PASSWORD)
      expect(logs.flatMap((log) => log.mock.calls).flat().join(' ')).not.toContain(PASSWORD)
      logs.forEach((log) => log.mockRestore())
    })
  })

  describe('the console', () => {
    it('opens the one-time address in a window with no opener and keeps nothing of it', async () => {
      const server = await create()
      table[`POST ${serverPath('console')}`] = { body: { url: CONSOLE_URL, expiresAt: '2030-01-01T00:05:00Z' } }

      expect(await server.openConsole()).toBe(ActionOutcome.Succeeded)

      expect(open).toHaveBeenCalledExactlyOnceWith(CONSOLE_URL, '_blank', 'noopener,noreferrer')
      const state = JSON.stringify({
        capabilities: server.capabilities.value, usage: server.usage.value, images: server.images.value, error: server.error.value, password: server.rootPassword.value
      })
      expect(state).not.toContain(CONSOLE_URL)
    })

    it('opens nothing when the console is refused', async () => {
      const server = await create()
      table[`POST ${serverPath('console')}`] = { status: 502, body: { type: 'VIRTUAL_SERVER_CONSOLE_UPSTREAM_FAILED', detail: 'No console.' } }

      expect(await server.openConsole()).toBe(ActionOutcome.Failed)

      expect(open).not.toHaveBeenCalled()
      expect(server.error.value).toBe('No console.')
    })

    it('opens nothing when the answer arrives after its owner went away', async () => {
      const server = await create()
      const held = heldReply()
      table[`POST ${serverPath('console')}`] = held.reply
      const opening = server.openConsole()
      await waitUntil(() => expect(held.waiting()).toBe(1))

      scope.stop()
      held.release({ body: { url: CONSOLE_URL, expiresAt: '2030-01-01T00:05:00Z' } })
      await opening

      expect(open).not.toHaveBeenCalled()
    })
  })
})
