/**
 * Unit tests of the servers helpers: state, load and account usage, for a list row and for a lean option alike, and the facts of a card.
 */
import { describe, expect, it } from 'vitest'
import { EMPTY_VALUE } from '@/lib/format'
import { VIRTUAL_SERVER_LINK_KEYS, VIRTUAL_SERVER_LINK_TONES, VIRTUAL_SERVER_STATUS_KEYS, isPluginServer, platformServerOf, virtualServerPlanLabel, SERVERS_GROUP_STATE_KEYS, SERVERS_GROUP_STATE_TONES, SERVER_STATE_KEYS, SERVER_STATE_TONES, ServerFactKey, serverAccountsLabel, serverFacts, serverLoadPercent, serverNameServerHosts, serverOnlineMessage, serverState, summarizeServers } from '@/lib/servers'
import { ServerState, ServersGroupState } from '@/types/server'
import { VirtualServerLinkState, VirtualServerRemoteStatus } from '@/types/serverenums'
import { serverDto, serverModuleOptionDtos, serverOptionDto } from '../helpers/serverFixtures'

describe('serverState', () => {
  it('maps the last connection result to a state', () => {
    expect(serverState(serverDto({ isOnline: true }))).toBe(ServerState.Online)
    expect(serverState(serverDto({ isOnline: false }))).toBe(ServerState.Offline)
    expect(serverState(serverDto({ isOnline: null }))).toBe(ServerState.Untested)
  })

  it('reads a lean option the same way', () => {
    expect(serverState(serverOptionDto({ isOnline: false }))).toBe(ServerState.Offline)
  })
})

describe('serverLoadPercent', () => {
  it('is the share of capacity in use', () => {
    expect(serverLoadPercent(serverDto({ accountsCount: 25 }))).toBe(25)
  })

  it('is null for unlimited capacity or an unknown count', () => {
    expect(serverLoadPercent(serverDto({ limits: { maxAccounts: null, isDefault: false, isDisabled: false } }))).toBeNull()
    expect(serverLoadPercent(serverDto({ accountsCount: null }))).toBeNull()
  })

  it('reads a lean option the same way, past a full server too', () => {
    expect(serverLoadPercent(serverOptionDto({ accountsCount: 30, limits: { maxAccounts: 120, isDefault: false, isDisabled: false } }))).toBe(25)
    expect(serverLoadPercent(serverOptionDto({ accountsCount: 130, limits: { maxAccounts: 100, isDefault: false, isDisabled: false } }))).toBe(130)
  })
})

describe('serverAccountsLabel', () => {
  it('writes count over limit, count over "Unlimited" for no limit, or a dash when the count is unknown', () => {
    expect(serverAccountsLabel(serverDto({ accountsCount: 12 }))).toBe('12 / 100')
    expect(serverAccountsLabel(serverDto({ accountsCount: 12, limits: { maxAccounts: null, isDefault: false, isDisabled: false } }))).toBe('12 / Unlimited')
    expect(serverAccountsLabel(serverDto({ accountsCount: null, limits: { maxAccounts: null, isDefault: false, isDisabled: false } }))).toBe('Unlimited')
    expect(serverAccountsLabel(serverDto({ accountsCount: null }))).toBe(EMPTY_VALUE)
  })
})

describe('server state vocabulary', () => {
  it('has a caption key and a tone for every state', () => {
    for (const state of Object.values(ServerState)) {
      expect(SERVER_STATE_KEYS[state]).toMatch(/^servers\.servers\./)
      expect(SERVER_STATE_TONES[state]).toBeTruthy()
    }
  })
})

describe('server group state vocabulary', () => {
  it('has a caption key and a tone for every group state', () => {
    for (const state of Object.values(ServersGroupState)) {
      expect(SERVERS_GROUP_STATE_KEYS[state]).toMatch(/^servers\.servers\./)
      expect(SERVERS_GROUP_STATE_TONES[state]).toBeTruthy()
    }
  })
})

describe('serverOnlineMessage', () => {
  it('writes the state, the account count and the version', () => {
    expect(serverOnlineMessage({ accountsCount: 15, version: '7.4.2' })).toBe('Online · 15 accounts · 7.4.2')
  })

  it('keeps a zero count, which is a known count', () => {
    expect(serverOnlineMessage({ accountsCount: 0, version: null })).toBe('Online · 0 accounts')
  })

  it('leaves out what the server did not report, with no separator left dangling', () => {
    expect(serverOnlineMessage({ accountsCount: 15, version: null })).toBe('Online · 15 accounts')
    expect(serverOnlineMessage({ accountsCount: null, version: '7.4.2' })).toBe('Online · 7.4.2')
    expect(serverOnlineMessage({ accountsCount: null, version: '' })).toBe('Online')
  })
})

describe('summarizeServers', () => {
  it('counts each state and stands for the group as partial when some servers are online and some offline, then offline, online, untested', () => {
    const online = serverOptionDto({ id: 1, isOnline: true })
    const offline = serverOptionDto({ id: 2, isOnline: false })
    const untested = serverOptionDto({ id: 3, isOnline: null })

    expect(summarizeServers([online, offline, untested])).toEqual({ state: ServersGroupState.Partial, online: 1, offline: 1, untested: 1, total: 3 })
    expect(summarizeServers([online, untested])).toEqual({ state: ServersGroupState.Online, online: 1, offline: 0, untested: 1, total: 2 })
    expect(summarizeServers([untested])).toEqual({ state: ServersGroupState.Untested, online: 0, offline: 0, untested: 1, total: 1 })
    expect(summarizeServers([offline, untested])).toEqual({ state: ServersGroupState.Offline, online: 0, offline: 1, untested: 1, total: 2 })
    expect(summarizeServers([online, online, offline])).toMatchObject({ state: ServersGroupState.Partial, online: 2, offline: 1 })
  })
})

describe('serverNameServerHosts', () => {
  it('lists the nameserver host names that are set, in order', () => {
    const server = serverDto()
    server.nameServers.ns1Hostname = 'ns1.example.com'
    server.nameServers.ns3Hostname = 'ns3.example.com'

    expect(serverNameServerHosts(server)).toEqual(['ns1.example.com', 'ns3.example.com'])
  })

  it('is empty when none is set', () => {
    expect(serverNameServerHosts(serverDto())).toEqual([])
  })
})

describe('serverFacts', () => {
  it('draws the services, their monthly revenue and the connection of a server with no group, datacenter or nameservers', () => {
    const facts = serverFacts(serverDto())

    expect(facts.map((fact) => fact.key)).toEqual([ServerFactKey.Services, ServerFactKey.Revenue, ServerFactKey.Connection])
    expect(facts.map((fact) => fact.values)).toEqual([['3'], ['45.00 USD / month'], ['API over HTTPS']])
  })

  it('adds the group, datacenter and nameservers when the server has them, in display order', () => {
    const server = serverDto({ serverGroupName: 'Shared', hosting: { datacenter: 'Frankfurt', serverStatusAddress: null, webmailAddress: null, monthlyCost: 20 } })
    server.nameServers.ns1Hostname = 'ns1.example.com'
    server.nameServers.ns2Hostname = 'ns2.example.com'

    const facts = serverFacts(server)

    expect(facts.map((fact) => fact.key)).toEqual([
      ServerFactKey.Group,
      ServerFactKey.Datacenter,
      ServerFactKey.Services,
      ServerFactKey.Revenue,
      ServerFactKey.Connection,
      ServerFactKey.NameServers,
    ])
    expect(facts[0]?.values).toEqual(['Shared'])
    expect(facts[5]?.values).toEqual(['ns1.example.com', 'ns2.example.com'])
  })

  it('leaves the services and the revenue out when the list did not report them, and names an unencrypted connection', () => {
    const server = serverDto({ usage: null })
    server.endpoint.useSSL = false

    const facts = serverFacts(server)

    expect(facts.map((fact) => fact.key)).toEqual([ServerFactKey.Connection])
    expect(facts[0]?.values).toEqual(['API over HTTP'])
  })

  it('shows a server without active services as zero, not as missing', () => {
    const facts = serverFacts(serverDto({ usage: { activeServices: 0, monthlyRevenue: 0, currency: 'USD' } }))

    expect(facts.find((fact) => fact.key === ServerFactKey.Services)?.values).toEqual(['0'])
    expect(facts.find((fact) => fact.key === ServerFactKey.Revenue)?.values).toEqual(['0.00 USD / month'])
  })
})

describe('virtual server platform helpers', () => {
  const modules = serverModuleOptionDtos()

  it('tells a server a plugin declares from a built in one, ignoring the case of the module id', () => {
    expect(isPluginServer(serverDto({ module: 'hestiacp' }), modules)).toBe(true)
    expect(isPluginServer(serverDto({ module: 'HestiaCP' }), modules)).toBe(true)
    expect(isPluginServer(serverDto({ module: 'Linux' }), modules)).toBe(false)
    expect(isPluginServer(serverDto({ module: 'gone' }), modules)).toBe(false)
  })

  it('picks the first plugin server of a group as the platform to ask, or none', () => {
    const group = [serverDto({ id: 1, module: 'Linux' }), serverDto({ id: 2, module: 'hestiacp' }), serverDto({ id: 3, module: 'hestiacp' })]

    expect(platformServerOf(group, modules)).toBe(2)
    expect(platformServerOf([group[0]!], modules)).toBeNull()
    expect(platformServerOf([], modules)).toBeNull()
  })

  it('words a plan with the figures the platform reported and leaves out the others', () => {
    const gib = 1024 ** 3

    expect(virtualServerPlanLabel({ name: 'Small', displayName: null, cpuCores: 2, memoryBytes: 4 * gib, diskBytes: 80 * gib }, 'en')).toBe('Small · 2 vCPU · 4 GB RAM · 80 GB disk')
    expect(virtualServerPlanLabel({ name: 'Large', displayName: null, cpuCores: null, memoryBytes: null, diskBytes: null }, 'en')).toBe('Large')
    expect(virtualServerPlanLabel({ name: 'Mid', displayName: null, cpuCores: 1, memoryBytes: null, diskBytes: 20 * gib }, 'en')).toBe('Mid · 1 vCPU · 20 GB disk')
  })

  it('has a caption key and a tone for every link state and a caption key for every status', () => {
    for (const state of Object.values(VirtualServerLinkState)) {
      expect(VIRTUAL_SERVER_LINK_KEYS[state]).toMatch(/^servers\.remote\./)
      expect(VIRTUAL_SERVER_LINK_TONES[state]).toBeTruthy()
    }
    for (const status of Object.values(VirtualServerRemoteStatus)) {
      expect(VIRTUAL_SERVER_STATUS_KEYS[status]).toMatch(/^servers\.remote\./)
    }
  })
})
