/**
 * Unit tests for the free-trial start store against the real API composable and transport, with a stub BFF.
 *
 * @module tests/stores/trialstart.test
 */
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { useTrialStartStore } from '~/stores/trialstart'

/** The BFF path of a trial start. */
const TRIAL_PATH = '/api/portal/client/services/trial'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

describe('trial start store', () => {
  beforeEach(async () => {
    setActivePinia(createPinia())
    table = { [`POST ${TRIAL_PATH}`]: { body: 42 }, 'GET /api/portal/client/services': { body: [] } }
    stub = await startTransport(routeTable(table))
  })

  afterEach(async () => {
    await stub.close()
  })

  it('answers the id of the new service', async () => {
    expect(await useTrialStartStore().start({ productId: 3 })).toBe(42)
  })

  it('sends one request when pressed twice', async () => {
    const store = useTrialStartStore()

    await Promise.all([store.start({ productId: 3 }), store.start({ productId: 3 })])

    expect(requestsTo(stub.requests, TRIAL_PATH)).toHaveLength(1)
  })

  it('keeps the sentence of a refusal', async () => {
    table[`POST ${TRIAL_PATH}`] = { status: 409, body: { statusMessage: 'Already used.', data: { code: 'ORDER_TRIAL_ALREADY_USED', title: 'Already used.' } } }
    const store = useTrialStartStore()

    expect(await store.start({ productId: 3 })).toBeNull()
    expect(store.error).toBe('Already used.')
    expect(store.needsVerifiedEmail).toBe(false)
  })

  it('notes a refusal for an unconfirmed email address', async () => {
    table[`POST ${TRIAL_PATH}`] = { status: 403, body: { data: { code: 'TRIAL_EMAIL_NOT_VERIFIED', title: 'Confirm your email.' } } }
    const store = useTrialStartStore()

    await store.start({ productId: 3 })

    expect(store.needsVerifiedEmail).toBe(true)
  })
})
