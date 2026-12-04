/**
 * Tests for the services store loads and typed writes: a load puts the API's sentence into
 * `error`, a mutation into `actionError`, a refused save exposes the field messages, and the
 * request bodies match what the API expects. The requests go through the real `useApi` transport.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { translate } from '@/lib/translate'
import { useServicesStore } from '@/stores/services'
import { BillingCycle, PanelEntryKind, PanelSyncField, PanelSyncOutcome, ServiceStatus } from '@/types/service'
import { json, problem, stubFetch, stubOffline, callOf, invalid } from '../helpers/fetch'

/**
 * The refusal a panel plugin answers when it cannot do an operation.
 *
 * @param detail - The sentence the API sends.
 * @returns A 409 problem response carrying the `PANEL_OPERATION_NOT_SUPPORTED` code.
 */
const notSupported = (detail: string): Response =>
  json({ type: 'PANEL_OPERATION_NOT_SUPPORTED', title: 'Not supported', status: 409, detail }, 409)

describe('servicesStore', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('fetchAll requests the current page and fills the list', async () => {
    const mock = stubFetch(json({ items: [{ id: 1 }], totalCount: 9 }))
    const store = useServicesStore()

    expect(await store.fetchAll(3)).toBe(true)
    expect(callOf(mock).url).toBe('/api/services?page=3&pageSize=20')
    expect(store.services).toEqual([{ id: 1 }])
    expect(store.totalCount).toBe(9)
    expect(store.loading).toBe(false)
  })

  it('fetchAll sends the search as typed and the status, product and billing cycle filters', async () => {
    const mock = stubFetch(json({ items: [], totalCount: 0 }))
    const store = useServicesStore()

    expect(await store.fetchAll(2, {
      search: 'shop.example',
      status: ServiceStatus.Suspended,
      productId: 4,
      billingCycle: BillingCycle.Annual,
    })).toBe(true)
    expect(callOf(mock).url).toBe('/api/services?page=2&pageSize=20&search=shop.example&status=Suspended&productId=4&billingCycle=Annual')
  })

  it('fetchAll reports the API sentence, and the no-answer sentence offline', async () => {
    const store = useServicesStore()
    stubFetch(problem('Not allowed.', 403))
    expect(await store.fetchAll(1)).toBe(false)
    expect(store.error).toBe('Not allowed.')

    stubOffline()
    expect(await store.fetchAll(1)).toBe(false)
    expect(store.error).toBe(translate('errors.noAnswer'))
  })

  it('fetchClientPage and fetchClientServices filter by client', async () => {
    const mock = stubFetch(json({ items: [{ id: 5 }], totalCount: 1 }))
    const store = useServicesStore()

    expect(await store.fetchClientPage(7, 2, 10)).toEqual({ items: [{ id: 5 }], totalCount: 1 })
    expect(await store.fetchClientServices(7)).toEqual([{ id: 5 }])
    expect(callOf(mock, 0).url).toBe('/api/services?clientId=7&page=2&pageSize=10')
    expect(callOf(mock, 1).url).toBe('/api/services?clientId=7&page=1&pageSize=100')
    expect(store.services).toEqual([])
  })

  it('fetchClientPage sends the filters of the list with the client and leaves the shared list alone', async () => {
    const mock = stubFetch(json({ items: [{ id: 5 }], totalCount: 1 }))
    const store = useServicesStore()

    expect(await store.fetchClientPage(7, 1, 20, { search: 'vps', status: ServiceStatus.Active, billingCycle: BillingCycle.Monthly }))
      .toEqual({ items: [{ id: 5 }], totalCount: 1 })
    expect(callOf(mock).url).toBe('/api/services?clientId=7&page=1&pageSize=20&search=vps&status=Active&billingCycle=Monthly')
    expect(store.services).toEqual([])
  })

  it('a refused save returns false with the sentence and the field messages', async () => {
    const store = useServicesStore()
    stubFetch(invalid('Check the form.', { Quantity: ['Must be at least 1.'] }))

    expect(await store.updateBillingTerms(4, {
      productId: 2, quantity: 0, billingCycle: BillingCycle.Monthly, firstPaymentAmount: 0, recurringAmount: 0,
      nextRenewalAt: null, paymentMethod: null, promotionCode: null, subscriptionId: null,
    })).toBe(false)
    expect(store.actionError).toBe('Check the form.')
    expect(store.fieldErrors).toEqual({ quantity: 'Must be at least 1.' })

    stubFetch(new Response(null, { status: 204 }))
    expect(await store.unsuspend(4)).toBe(true)
    expect(await store.forcePowerOff(4)).toBe(true)
    expect(store.actionError).toBeNull()
    expect(store.fieldErrors).toEqual({})
  })

  it('section saves send their bodies to their own endpoints', async () => {
    const store = useServicesStore()
    const mock = stubFetch(new Response(null, { status: 204 }))

    expect(await store.updateHostingAccount(4, {
      serverId: null, domain: 'site.example', provisioningRef: null, dedicatedIp: null, username: null, password: null,
    })).toBe(true)
    expect(await store.updateAutomation(4, {
      autoRenew: true, overrideAutoSuspend: false, suspendUntil: null, autoTerminateEndOfCycle: true, autoTerminateReason: 'Leaving',
    })).toBe(true)
    expect(await store.updateNotes(4, { adminNotes: 'note' })).toBe(true)
    expect(await store.changeStatus(4, ServiceStatus.Active)).toBe(true)
    expect(await store.correctTerminationDate(4, '2030-06-01')).toBe(true)
    expect(callOf(mock, 0)).toMatchObject({ url: '/api/services/4/hosting-account', method: 'PUT', body: { domain: 'site.example' } })
    expect(callOf(mock, 1)).toMatchObject({ url: '/api/services/4/automation', body: { autoTerminateReason: 'Leaving' } })
    expect(callOf(mock, 2)).toMatchObject({ url: '/api/services/4/notes', body: { adminNotes: 'note' } })
    expect(callOf(mock, 3)).toMatchObject({ url: '/api/services/4/status', body: { status: 'Active' } })
    expect(callOf(mock, 4)).toMatchObject({ url: '/api/services/4/termination-date', body: { terminatedAt: '2030-06-01' } })
  })

  it('password and package changes send their bodies', async () => {
    const store = useServicesStore()
    const mock = stubFetch(new Response(null, { status: 204 }))

    expect(await store.changePassword(4, 'secret')).toBe(true)
    expect(await store.changePackage(4, 'Gold')).toBe(true)
    expect(await store.provision(4)).toBe(true)
    expect(callOf(mock, 0)).toMatchObject({ url: '/api/provisioning/4/change-password', body: { newPassword: 'secret' } })
    expect(callOf(mock, 1)).toMatchObject({ url: '/api/provisioning/4/change-package', body: { newPackage: 'Gold' } })
    expect(callOf(mock, 2)).toMatchObject({ url: '/api/provisioning/4/provision', method: 'POST' })
  })

  it('fetchById stores the detail in current', async () => {
    stubFetch(json({ id: 4 }))
    const store = useServicesStore()

    expect(await store.fetchById(4)).toBe(true)
    expect(store.current).toEqual({ id: 4 })
  })

  it('fetchById reports a refusal through error', async () => {
    stubFetch(problem('Service not found.', 404))
    const store = useServicesStore()

    expect(await store.fetchById(4)).toBe(false)
    expect(store.error).toBe('Service not found.')
  })

  it('fetchPackages answers the names the panel lists, and nothing when it refuses or is offline', async () => {
    const store = useServicesStore()
    const mock = stubFetch(json({ names: ['Starter', 'Business'] }))

    expect(await store.fetchPackages(4)).toEqual(['Starter', 'Business'])
    expect(callOf(mock).url).toBe('/api/provisioning/4/packages')

    stubFetch(problem('The control panel cannot do that.', 409))
    expect(await store.fetchPackages(4)).toEqual([])
    stubOffline()
    expect(await store.fetchPackages(4)).toEqual([])
    expect(store.error).toBeNull()
    expect(store.actionError).toBeNull()
  })

  it('fetchClientServices is silent on failure', async () => {
    stubOffline()
    const store = useServicesStore()

    expect(await store.fetchClientServices(7)).toEqual([])
    expect(store.error).toBeNull()
  })

  it('provisioning commands send the reason and report refusals', async () => {
    const mock = stubFetch(json({}))
    const store = useServicesStore()

    expect(await store.suspend(4, 'Admin suspended')).toBe(true)
    expect(JSON.parse(mock.mock.calls[0]![1].body as string)).toEqual({ reason: 'Admin suspended' })

    stubFetch(problem('Panel unreachable.', 502))
    expect(await store.terminate(4, 'Admin terminated')).toBe(false)
    expect(store.actionError).toBe('Panel unreachable.')
  })

  it('syncWithPanel keeps what the sync did, and clearSyncResult forgets it', async () => {
    const answer = {
      fields: [
        { field: PanelSyncField.Package, outcome: PanelSyncOutcome.Applied, panelValue: 'legacy' },
        { field: PanelSyncField.Domain, outcome: PanelSyncOutcome.Unsupported, panelValue: 'moved.example' },
      ],
    }
    const mock = stubFetch(json(answer))
    const store = useServicesStore()

    expect(await store.syncWithPanel(4, true)).toBe(true)
    expect(callOf(mock)).toMatchObject({ url: '/api/admin/services/4/sync-panel', method: 'POST', body: { pushPassword: true } })
    expect(store.syncResult).toEqual(answer)

    store.clearSyncResult()
    expect(store.syncResult).toBeNull()
  })

  it('syncWithPanel reports a refusal through actionError and keeps no result', async () => {
    const store = useServicesStore()
    stubFetch(json({ fields: [] }))
    await store.syncWithPanel(4, false)

    stubFetch(problem('The panel could not be read.', 502))
    expect(await store.syncWithPanel(4, false)).toBe(false)
    expect(store.actionError).toBe('The panel could not be read.')
    expect(store.syncResult).toBeNull()
  })

  it('fetchPanelEntry returns the single sign on address the panel issues', async () => {
    const store = useServicesStore()
    stubFetch(json({ url: 'https://panel.example/login' }))

    expect(await store.fetchPanelEntry(4)).toEqual({ kind: PanelEntryKind.SignedIn, url: 'https://panel.example/login' })
    expect(store.actionError).toBeNull()
  })

  it('fetchPanelEntry returns the login details when the plugin cannot sign anybody in but has them', async () => {
    const store = useServicesStore()
    const details = { username: 'ada', domain: 'site.example', serverAddress: '203.0.113.9', loginUrl: 'https://panel.example:8083/login/' }
    const mock = stubFetch(notSupported('The panel does not offer single sign on.'), json(details))

    expect(await store.fetchPanelEntry(4)).toEqual({ kind: PanelEntryKind.LoginDetails, details })
    expect(callOf(mock, 1).url).toBe('/api/provisioning/4/panel-login')
    expect(store.actionError).toBeNull()
  })

  it('fetchPanelEntry keeps the sign on sentence when the panel offers neither a link nor login details', async () => {
    const store = useServicesStore()
    stubFetch(notSupported('The panel does not offer single sign on.'), notSupported('The panel plugin does not declare the login capability.'))

    expect(await store.fetchPanelEntry(4)).toBeNull()
    expect(store.actionError).toBe('The panel does not offer single sign on.')
  })

  it('fetchPanelEntry does not ask for login details after any other refusal', async () => {
    const store = useServicesStore()
    const mock = stubFetch(problem('No panel.', 400))

    expect(await store.fetchPanelEntry(4)).toBeNull()
    expect(store.actionError).toBe('No panel.')
    expect(mock).toHaveBeenCalledTimes(1)
  })
})
