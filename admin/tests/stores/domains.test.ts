/**
 * Tests for the domains store loads and typed writes: a load puts the API's sentence into
 * `error`, a mutation into `actionError`, a refused save exposes the field messages, and the
 * request bodies match what the API expects. The requests go through the real `useApi` transport.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { translate } from '@/lib/translate'
import { useDomainsStore } from '@/stores/domains'
import { DomainFieldHolder, DomainFieldOperation, DomainStatus } from '@/types/domain'
import { json, problem, stubFetch, stubOffline, callOf, invalid } from '../helpers/fetch'

describe('domainsStore loads', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('fetchAll sends the trimmed search and fills the list', async () => {
    const mock = stubFetch(json({ items: [{ id: 1 }], totalCount: 31 }))
    const store = useDomainsStore()

    expect(await store.fetchAll(1, { search: '  exa  ' })).toBe(true)
    expect(callOf(mock).url).toBe('/api/domains?page=1&pageSize=20&search=exa')
    expect(store.domains).toEqual([{ id: 1 }])
    expect(store.totalCount).toBe(31)
    expect(store.loading).toBe(false)
  })

  it('fetchAll sends the status and the registrar filters with the page', async () => {
    const mock = stubFetch(json({ items: [], totalCount: 0 }))
    const store = useDomainsStore()

    await store.fetchAll(3, { status: DomainStatus.Active, registrarModule: 'registrar-one' })
    expect(callOf(mock).url).toBe('/api/domains?page=3&pageSize=20&status=Active&registrarModule=registrar-one')
  })

  it('fetchAll without filters asks for the plain page', async () => {
    const mock = stubFetch(json({ items: [], totalCount: 0 }))
    const store = useDomainsStore()

    await store.fetchAll(1)
    expect(callOf(mock).url).toBe('/api/domains?page=1&pageSize=20')
  })

  it('fetchAll reports the API sentence, and the no-answer sentence offline', async () => {
    const store = useDomainsStore()
    stubFetch(problem('Not allowed.', 403))
    expect(await store.fetchAll(1)).toBe(false)
    expect(store.error).toBe('Not allowed.')

    stubOffline()
    expect(await store.fetchAll(1)).toBe(false)
    expect(store.error).toBe(translate('errors.noAnswer'))
    expect(store.loading).toBe(false)
  })

  it('fetchById stores the detail and reports a refusal', async () => {
    const store = useDomainsStore()
    stubFetch(json({ id: 3 }))
    expect(await store.fetchById(3)).toBe(true)
    expect(store.current).toEqual({ id: 3 })

    stubFetch(problem('No such domain.', 404))
    expect(await store.fetchById(4)).toBe(false)
    expect(store.error).toBe('No such domain.')
  })
})

describe('domainsStore contact and extra fields', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('fetchContact reads the contact with its extra values, and gives null with a sentence when refused', async () => {
    const mock = stubFetch(json({ firstName: 'Ada', extendedAttributes: { 'holder-number': 'N-1' } }))
    const store = useDomainsStore()

    expect(await store.fetchContact(3)).toMatchObject({ extendedAttributes: { 'holder-number': 'N-1' } })
    expect(callOf(mock).url).toBe('/api/domains/3/contact')

    stubFetch(problem('No contact.', 404))
    expect(await store.fetchContact(3)).toBeNull()
    expect(store.contactReadError).toBe('No contact.')
  })

  it('fetchDomainFields asks for the domain, the operation and the holder, and reads none when refused', async () => {
    const mock = stubFetch(json([{ key: 'holder-number' }]))
    const store = useDomainsStore()

    expect(await store.fetchDomainFields('name.alpha', DomainFieldOperation.ContactChange, DomainFieldHolder.Organization))
      .toEqual([{ key: 'holder-number' }])
    expect(callOf(mock).url).toBe('/api/domains/fields?domain=name.alpha&operation=contactChange&holder=organization')

    stubFetch(problem('Refused.', 400))
    expect(await store.fetchDomainFields('name.alpha', DomainFieldOperation.ContactChange, DomainFieldHolder.Organization)).toEqual([])
  })

  it('modifyContact sends the extra values beside the contact, and keeps the refusal of each field', async () => {
    const mock = stubFetch(invalid('A required registry detail is missing.', { 'holder-number': ['A required registry detail is missing.'] }))
    const store = useDomainsStore()

    expect(await store.modifyContact(3, { firstName: 'Ann' }, { 'holder-number': '' })).toBe(false)
    expect(callOf(mock).body).toEqual({ firstName: 'Ann', extendedAttributes: { 'holder-number': '' } })
    expect(store.fieldErrors).toEqual({ 'holder-number': 'A required registry detail is missing.' })
  })
})

describe('domainsStore writes', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('a refused save returns false with the sentence and the field messages', async () => {
    const store = useDomainsStore()
    stubFetch(invalid('Check the form.', { RegistrationPeriod: ['Must be at least 1.'] }))

    expect(await store.update(3, {
      firstPaymentAmount: 0, recurringAmount: 0, paymentMethod: null, promotionCode: null,
      subscriptionId: null, adminNotes: null, expiresAt: null, nextDueDate: null,
      registrationPeriod: 0, status: DomainStatus.Active, nameservers: [],
    })).toBe(false)
    expect(store.actionError).toBe('Check the form.')
    expect(store.fieldErrors).toEqual({ registrationPeriod: 'Must be at least 1.' })

    stubFetch(new Response(null, { status: 204 }))
    expect(await store.register(3)).toBe(true)
    expect(store.actionError).toBeNull()
    expect(store.fieldErrors).toEqual({})
  })

  it('switches send { enabled } and rule calls send their bodies', async () => {
    const store = useDomainsStore()
    const mock = stubFetch(new Response(null, { status: 204 }))

    expect(await store.setAutoRenew(3, true)).toBe(true)
    expect(await store.addForwardingRule(3, 'info', 'me@example.com')).toBe(true)
    expect(await store.addDnsRecord(3, { type: 'A', host: '@', value: '1.2.3.4', ttl: 3600, priority: null })).toBe(true)
    expect(callOf(mock, 0)).toMatchObject({ url: '/api/domains/3/auto-renew', method: 'PUT', body: { value: true } })
    expect(callOf(mock, 1)).toMatchObject({ url: '/api/domains/3/email-forwarding', body: { source: 'info', destination: 'me@example.com' } })
    expect(callOf(mock, 2)).toMatchObject({ url: '/api/domains/3/dns', method: 'POST' })
  })

  it('setRegistrarAutoRenew sends { value } to the registrar route only', async () => {
    const store = useDomainsStore()
    const mock = stubFetch(new Response(null, { status: 204 }))

    expect(await store.setRegistrarAutoRenew(3, false)).toBe(true)
    expect(mock).toHaveBeenCalledTimes(1)
    expect(callOf(mock, 0)).toMatchObject({ url: '/api/domains/3/registrar-auto-renew', method: 'PUT', body: { value: false } })
  })

  it('getEppCode returns the code, null with actionError when refused', async () => {
    const store = useDomainsStore()
    stubFetch(json({ eppCode: 'abc123' }))
    expect(await store.getEppCode(3)).toBe('abc123')

    stubFetch(problem('Domain is locked.', 409))
    expect(await store.getEppCode(3)).toBeNull()
    expect(store.actionError).toBe('Domain is locked.')
  })
})

describe('domainsStore', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('fetchClientPage returns the page without touching the shared list', async () => {
    stubFetch(json({ items: [{ id: 1 }], totalCount: 1 }))
    const store = useDomainsStore()

    expect(await store.fetchClientPage(7, 1, 20)).toEqual({ items: [{ id: 1 }], totalCount: 1 })
    expect(store.domains).toEqual([])
    expect(store.loading).toBe(false)
  })

  it('fetchClientPage returns null and sets error on refusal', async () => {
    stubFetch(problem('No access.', 403))
    const store = useDomainsStore()

    expect(await store.fetchClientPage(7, 1, 20)).toBeNull()
    expect(store.error).toBe('No access.')
  })

  it('mutations send the verb and body, and report the outcome', async () => {
    const mock = stubFetch(json({}))
    const store = useDomainsStore()

    expect(await store.renew(3, 2)).toBe(true)
    expect(mock.mock.calls[0]![0]).toBe('/api/domains/3/renew')
    expect(JSON.parse(mock.mock.calls[0]![1].body as string)).toEqual({ years: 2 })
    expect(await store.setLock(3, true)).toBe(true)
    expect(await store.deleteDnsRecord(3, 9)).toBe(true)
  })

  it('a refused mutation sets actionError, and the next success clears it', async () => {
    const store = useDomainsStore()
    stubFetch(problem('Registrar is down.', 502))
    expect(await store.register(3)).toBe(false)
    expect(store.actionError).toBe('Registrar is down.')

    stubFetch(json({}))
    expect(await store.register(3)).toBe(true)
    expect(store.actionError).toBeNull()
  })

  it('cancelTransfer reports the unsupported sentence as actionError', async () => {
    const store = useDomainsStore()
    stubFetch(problem("The registrar does not offer this action. Please contact the registrar's support.", 409))

    expect(await store.cancelTransfer(3)).toBe(false)
    expect(store.actionError).toBe("The registrar does not offer this action. Please contact the registrar's support.")
  })

  it('fetchRoleContacts reads the contacts, and reports a refusal apart from error', async () => {
    const store = useDomainsStore()
    const contacts = { administrative: null, technical: null, financial: null }
    const mock = stubFetch(json(contacts))

    expect(await store.fetchRoleContacts(3)).toBe(true)
    expect(callOf(mock).url).toBe('/api/domains/3/contacts')
    expect(store.roleContacts).toEqual(contacts)

    stubFetch(problem('Not allowed.', 403))
    expect(await store.fetchRoleContacts(3)).toBe(false)
    expect(store.roleContacts).toBeNull()
    expect(store.roleContactsError).toBe('Not allowed.')
    expect(store.error).toBeNull()
    expect(store.roleContactsLoading).toBe(false)
  })

  it('getEppCode returns the code, null on failure', async () => {
    const store = useDomainsStore()
    stubFetch(json({ eppCode: 'ABC123' }))
    expect(await store.getEppCode(3)).toBe('ABC123')

    stubOffline()
    expect(await store.getEppCode(3)).toBeNull()
    expect(store.actionError).toBe('Could not reach the server. Check your connection and try again.')
  })
})
