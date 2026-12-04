/**
 * Tests for `composables/useMyLicence.ts`: the read of the licence, the change of its address with its in-flight flag,
 * and the API sentence kept for every refusal.
 *
 * Nothing of our own is replaced: the real API composable and transport run against a stub server playing the BFF.
 *
 * @module tests/composables/useMyLicence.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { effectScope } from 'vue'
import type { EffectScope } from 'vue'
import { useMyLicence } from '~/composables/useMyLicence'
import { ActionOutcome } from '~/types/actionoutcome'
import { LicenceBindingKind, LicenceStatus } from '~/types/servicelicence'
import type { ServiceLicence } from '~/types/servicelicence'
import { bodyOf } from '~/tests/helpers/requestBody'
import { heldReply, requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'

/** The BFF path of the licence of service 6. */
const LICENCE_PATH = '/api/portal/client/services/6/licence'

/** The BFF path of the change of the address of service 6. */
const REBIND_PATH = '/api/portal/client/services/6/licence/rebind'

/** An active licence bound to an address. */
const LICENCE: ServiceLicence = {
  productId: 'lic-1',
  binding: '203.0.113.7',
  bindingKind: LicenceBindingKind.IpAddress,
  status: LicenceStatus.Active,
  expiresAt: null
}

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

/** The scope the composable runs in, as a component's setup would give it. */
let scope: EffectScope

/**
 * Creates the composable inside its own scope.
 *
 * @returns What the composable returns.
 */
const create = (): ReturnType<typeof useMyLicence> => scope.run(() => useMyLicence('6'))!

beforeEach(async () => {
  table = { [`GET ${LICENCE_PATH}`]: { body: LICENCE } }
  stub = await startTransport(routeTable(table))
  scope = effectScope()
})

afterEach(async () => {
  scope.stop()
  await stub.close()
})

describe('useMyLicence', () => {
  it('reads the licence of the service', async () => {
    const licence = create()

    await licence.load()

    expect(licence.licence.value).toEqual(LICENCE)
    expect(licence.loadError.value).toBe('')
    expect(licence.loading.value).toBe(false)
  })

  it('keeps the API sentence when the licence cannot be read', async () => {
    table[`GET ${LICENCE_PATH}`] = { status: 502, body: { type: 'SERVICE_LICENCE_UPSTREAM_FAILED', detail: 'The licence provider is down.' } }
    const licence = create()

    await licence.load()

    expect(licence.licence.value).toBeNull()
    expect(licence.loadError.value).toBe('The licence provider is down.')
  })

  it('posts the trimmed address and keeps the licence the backend answers with', async () => {
    table[`POST ${REBIND_PATH}`] = { body: { ...LICENCE, binding: '198.51.100.4' } }
    const licence = create()

    const outcome = await licence.rebind('  198.51.100.4 ')

    expect(outcome).toBe(ActionOutcome.Succeeded)
    expect(bodyOf(requestsTo(stub.requests, REBIND_PATH)[0])).toEqual({ binding: '198.51.100.4' })
    expect(licence.licence.value?.binding).toBe('198.51.100.4')
    expect(licence.rebindError.value).toBe('')
  })

  it.each([
    [400, 'LICENCE_BINDING_INVALID', 'Not an IP address or host name.'],
    [409, 'PANEL_ADDRESS_TAKEN', 'That address is already licensed.'],
    [409, 'PANEL_ADDRESS_INVALID', 'That address cannot be licensed.'],
    [502, 'SERVICE_LICENCE_UPSTREAM_FAILED', 'The licence provider is down.']
  ])('keeps the API sentence of a refused change (%s %s)', async (status, code, detail) => {
    table[`POST ${REBIND_PATH}`] = { status, body: { type: code, detail } }
    const licence = create()
    await licence.load()

    const outcome = await licence.rebind('x')

    expect(outcome).toBe(ActionOutcome.Failed)
    expect(licence.rebindError.value).toBe(detail)
    expect(licence.licence.value?.binding).toBe('203.0.113.7')
  })

  it('runs one change at a time', async () => {
    const held = heldReply()
    table[`POST ${REBIND_PATH}`] = held.reply
    const licence = create()

    const first = licence.rebind('198.51.100.4')
    await waitUntil(() => expect(licence.rebinding.value).toBe(true))
    await waitUntil(() => expect(held.waiting()).toBe(1))
    const second = await licence.rebind('198.51.100.5')
    held.release({ body: { ...LICENCE, binding: '198.51.100.4' } })

    expect(second).toBe(ActionOutcome.Failed)
    expect(await first).toBe(ActionOutcome.Succeeded)
    expect(requestsTo(stub.requests, REBIND_PATH)).toHaveLength(1)
    expect(licence.rebinding.value).toBe(false)
  })

  it('drops an answer that arrives after its scope has ended', async () => {
    const held = heldReply()
    table[`GET ${LICENCE_PATH}`] = held.reply
    const licence = create()

    const reading = licence.load()
    await waitUntil(() => expect(licence.loading.value).toBe(true))
    await waitUntil(() => expect(held.waiting()).toBe(1))
    scope.stop()
    held.release({ body: LICENCE })
    await reading

    expect(licence.licence.value).toBeNull()
  })
})
