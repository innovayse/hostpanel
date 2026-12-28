/**
 * Fixtures for the servers screen: one provisioning server as a page of `GET /api/admin/servers` returns it,
 * with its SSH key management settings and agent installer setup.
 */
import type { PaginatedList } from '../../src/types/paginatedlist'
import type {
  ServerDto,
  ServerGroupDto,
  ServerModuleOptionDto,
  TestConnectionResultDto,
  VirtualServerImageDto,
  VirtualServerLocationDto,
  VirtualServerPlanDto,
  VirtualServerReconciliationRowDto,
} from '../../src/types/server'
import { ServerModuleSource, VirtualServerLinkState, VirtualServerRemoteStatus } from '../../src/types/serverenums'
import type { ServerSshSettingsDto, ServerSshSetupDto } from '../../src/types/serverssh'

/** The control panel modules the server form and the module filter offer: the host's own and one a plugin declares. */
export const serverModules: ServerModuleOptionDto[] = [
  { id: 'Linux', name: 'Linux', source: ServerModuleSource.BuiltIn, supportsReseller: false },
  { id: 'hestiacp', name: 'Hestia Control Panel', source: ServerModuleSource.Plugin, supportsReseller: false },
]

/** A reachable control-panel server that is the default for its module. */
export const hostServer: ServerDto = {
  id: 1,
  name: 'host1',
  endpoint: {
    hostname: 'host1.example.test',
    apiHost: null,
    ipAddress: '203.0.113.10',
    assignedIpAddresses: null,
    useSSL: true,
    acceptsSelfSignedCertificate: false,
  },
  module: 'Linux',
  username: 'root',
  limits: { maxAccounts: 100, isDefault: true, isDisabled: false },
  hosting: { datacenter: null, serverStatusAddress: null, webmailAddress: null, monthlyCost: 20 },
  nameServers: {
    ns1Hostname: null,
    ns1Ip: null,
    ns2Hostname: null,
    ns2Ip: null,
    ns3Hostname: null,
    ns3Ip: null,
    ns4Hostname: null,
    ns4Ip: null,
    ns5Hostname: null,
    ns5Ip: null,
  },
  serverGroupId: null,
  serverGroupName: null,
  createdAt: '2026-01-01T00:00:00Z',
  isOnline: null,
  lastTestedAt: null,
  accountsCount: 12,
  credentials: { hasPassword: false, hasApiToken: false, hasAccessHash: true },
  usage: { activeServices: 3, monthlyRevenue: 45, currency: 'USD' },
}

/**
 * Wraps servers in the page shape `GET /api/admin/servers` answers with.
 *
 * @param items - The rows of the page.
 * @returns The page.
 */
export const serverPage = (items: ServerDto[]): PaginatedList<ServerDto> => ({
  items,
  totalCount: items.length,
  pageNumber: 1,
  pageSize: 20,
  totalPages: 1,
})

/** `POST /api/admin/servers/1/test-connection` when the panel answers. */
export const connectionOk: TestConnectionResultDto = {
  connected: true,
  accountsCount: 12,
  version: '7.4.2',
  errorCode: null,
  errorMessage: null,
  testedAt: '2026-10-01T00:00:00Z',
}

/** SSH key management settings of {@link hostServer}, with a management key already stored. */
export const hostServerSsh: ServerSshSettingsDto = {
  serverId: hostServer.id,
  isSupported: true,
  isEnabled: false,
  sshHostname: 'host1.example.test',
  sshPort: 2222,
  agentHost: 'host1.internal.test',
  agentPort: 22,
  agentUsername: 'hpsshkeys',
  hasAgentPrivateKey: true,
  agentHostKeyFingerprint: 'SHA256:p6R0QgF93KJCG8T5VLbbvfWcFGdwzv2ViKOejXV5TLw',
  connectTimeoutSeconds: 10,
  operationTimeoutSeconds: 20,
  isHealthy: null,
  lastHealthCheckAt: null,
}

/** The agent profile id the e2e servers install: the id a panel plugin ships. */
export const SSH_AGENT_PROFILE = 'examplepanel'

/** Agent installer setup of {@link hostServer} before any identity exists, with no source address configured. */
export const hostServerSshSetup: ServerSshSetupDto = {
  serverId: hostServer.id,
  profile: SSH_AGENT_PROFILE,
  publicKey: null,
  binding: null,
  agentUsername: 'hpsshkeys',
  bundleVersion: '1.1.0',
  bundleSha256: 'e'.repeat(64),
  bundlePath: '/api/public/ssh-agent/bundle.tar.gz',
  sourceAddresses: [],
}

/** The module a virtual server plugin declares. */
export const VIRTUAL_SERVER_MODULE = 'cloudvps'

/** The module options when a virtual server plugin and a hosting panel plugin are installed. */
export const virtualServerModules: ServerModuleOptionDto[] = [
  ...serverModules,
  { id: VIRTUAL_SERVER_MODULE, name: 'Cloud VPS', source: ServerModuleSource.Plugin, supportsReseller: false },
]

/** A server of the virtual server platform. */
export const platformServer: ServerDto = { ...hostServer, id: 21, name: 'cloud-1', module: VIRTUAL_SERVER_MODULE, serverGroupId: 31, serverGroupName: 'Cloud' }

/** A server of a hosting panel plugin: asked for plans, it answers that it is no virtual server platform. */
export const panelPluginServer: ServerDto = { ...hostServer, id: 22, name: 'hestia-1', module: 'hestiacp', serverGroupId: 32, serverGroupName: 'Hestia' }

/** The server group of the virtual server platform. */
export const platformGroup: ServerGroupDto = { id: 31, name: 'Cloud', fillType: 'LeastFull', servers: [platformServer], createdAt: '2026-01-01T00:00:00Z' }

/** The server group of the hosting panel plugin. */
export const panelPluginGroup: ServerGroupDto = { id: 32, name: 'Hestia', fillType: 'LeastFull', servers: [panelPluginServer], createdAt: '2026-01-01T00:00:00Z' }

/** The plans the platform offers. */
export const platformPlans: VirtualServerPlanDto[] = [
  { name: 'Small', displayName: null, cpuCores: 2, memoryBytes: 4 * 1024 ** 3, diskBytes: 80 * 1024 ** 3 },
  { name: 'Large', displayName: null, cpuCores: null, memoryBytes: null, diskBytes: null },
]

/** The images the platform offers. */
export const platformImages: VirtualServerImageDto[] = [
  { id: 'img-ubuntu', name: 'Ubuntu 24.04' },
  { id: 'img-debian', name: 'Debian 12' },
]

/** The locations the platform offers: two take every plan, one only the small plan. */
export const platformLocations: VirtualServerLocationDto[] = [
  { id: 'loc-fra', name: 'Frankfurt', countryCode: 'DE', city: 'Frankfurt', availablePlans: null },
  { id: 'loc-ams', name: 'Amsterdam', countryCode: 'NL', city: 'Amsterdam', availablePlans: ['Small'] },
  { id: 'loc-lon', name: 'London', countryCode: 'GB', city: 'London', availablePlans: null },
]

/** The comparison of the platform's servers with the host's services: one of each state. */
export const platformReconciliation: VirtualServerReconciliationRowDto[] = [
  { state: VirtualServerLinkState.Linked, provisioningRef: 'vm-1', name: 'web-1', status: VirtualServerRemoteStatus.Active, plan: 'Small', serviceId: 5 },
  { state: VirtualServerLinkState.Unlinked, provisioningRef: 'vm-2', name: 'stray-2', status: VirtualServerRemoteStatus.Suspended, plan: 'Large', serviceId: null },
  { state: VirtualServerLinkState.ServiceMissing, provisioningRef: 'vm-3', name: null, status: null, plan: null, serviceId: 9 },
]

/**
 * The problem body a refused virtual server read answers.
 *
 * @param code - The machine-readable code, carried in `type`.
 * @returns The 409 body.
 */
export const virtualServerRefusal = (code: string): { type: string; title: string; status: number; detail: string } => ({
  type: code,
  title: 'Refused',
  status: 409,
  detail: 'The platform cannot do that.',
})
