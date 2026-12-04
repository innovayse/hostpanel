/**
 * Pinia store for provisioning servers and server groups.
 *
 * Servers are read a page at a time for the list screen and as one unpaged lean lookup for the screens that choose a server
 * or sum up all of them; groups are always read whole. A write does not read a list again: the screen that wrote reloads
 * the page the address names. The only caller of `useServersApi`; a refusal is kept as the API's own sentence, never thrown.
 */

import { defineStore } from 'pinia'
import { ref } from 'vue'
import { useServersApi } from '@/composables/apis/useServersApi'
import { DEFAULT_PAGE_SIZE } from '@/lib/limits'
import { runAction } from '@/lib/runAction'
import type { CertificateProductDto } from '@/types/certificate'
import type { LicenceProductDto } from '@/types/licence'
import type {
  ServerDto,
  ServerGroupDto,
  ServerGroupPayload,
  ServerListFilters,
  ServerModuleOptionDto,
  ServerOptionDto,
  ServerPayload,
  ServerPluginSettingDto,
  TestConnectionResultDto,
  VirtualServerImageDto,
  VirtualServerLocationDto,
  VirtualServerPlanDto,
  VirtualServerReconciliationRowDto,
} from '@/types/server'

/** Manages all provisioning server and server group state for the admin panel. */
export const useServersStore = defineStore('servers', () => {
  const api = useServersApi()

  /** The servers of the loaded page. */
  const servers = ref<ServerDto[]>([])

  /** Items per page; the store owns it so a screen never names it. */
  const pageSize = ref(DEFAULT_PAGE_SIZE)

  /** Total number of matching servers across all pages. */
  const totalCount = ref(0)

  /** Every server as a lean option, for the screens that choose a server or sum up all of them. */
  const serverOptions = ref<ServerOptionDto[]>([])

  /** The control panel modules a server can be given: the host's own and the ones installed panel plugins declare. */
  const moduleOptions = ref<ServerModuleOptionDto[]>([])

  /** All server groups with their assigned servers. */
  const groups = ref<ServerGroupDto[]>([])

  /** True while a page of servers or the groups are being read. */
  const loading = ref(false)

  /** True while the option lookup is being read, so a picker opening never turns the list screen into placeholders. */
  const optionsLoading = ref(false)

  /** Sentence for the last failed load, null when none. */
  const error = ref<string | null>(null)

  /** Sentence for the last failed create, update, delete or connection test, null when none. */
  const actionError = ref<string | null>(null)

  /** Per-field sentences of the last refused create or update (camelCase keys), empty when none. */
  const fieldErrors = ref<Record<string, string>>({})

  /** True while the plans and images, or the remote servers, of a virtual server platform are being read. */
  const virtualServerLoading = ref(false)

  /** Sentence for the last refused virtual server read, null when none. */
  const virtualServerError = ref<string | null>(null)

  /** Machine-readable code of the last refused virtual server read, null when none; it tells "not a virtual server" from a failure. */
  const virtualServerCode = ref<string | null>(null)

  /**
   * Sentence for the last refused location read, null when none. Kept apart from {@link virtualServerError}: a platform that
   * lists no locations (its plugin does not declare them) still offers its plans and images.
   */
  const virtualServerLocationsError = ref<string | null>(null)

  /** Sentence for the last refused read of a licence reseller account's products, null when none. */
  const licenceProductsError = ref<string | null>(null)

  /** Machine-readable code of the last refused licence products read, null when none; it tells "not a licence plugin" from a failure. */
  const licenceProductsCode = ref<string | null>(null)

  /** Machine-readable code of the last refused certificate products read, null when none; it tells "not a certificate plugin" from a failure. */
  const certificateProductsCode = ref<string | null>(null)

  /** Sentence for the last refused read of a certificate authority account's products, null when none. */
  const certificateProductsError = ref<string | null>(null)

  /** Sentence for the last refused read of a module's per-server plugin fields, null when none. */
  const pluginSettingsError = ref<string | null>(null)

  /**
   * Loads one page of the server list. The page, the search and the filters come from the list's address, so the store
   * keeps no copy of them.
   *
   * @param page - Page to load, 1-based.
   * @param filters - The search text, the module and the last known state; empty for none.
   * @returns True when loaded; false when refused (see `error`).
   */
  const fetchServers = async (page: number, filters: ServerListFilters = {}): Promise<boolean> => {
    loading.value = true
    const result = await runAction(error, () =>
      api.listServers({ ...filters, page, pageSize: pageSize.value, search: filters.search?.trim() }),
    )
    loading.value = false
    if (result.ok) {
      servers.value = result.value.items
      totalCount.value = result.value.totalCount
    }
    return result.ok
  }

  /**
   * Loads every server as a lean option into `serverOptions`, for a picker or a summary of all servers.
   *
   * @param module - Keep only the servers that run this module; every server when omitted.
   * @returns Resolves when the request is over; a refusal is left in `error`.
   */
  const fetchServerOptions = async (module?: string): Promise<void> => {
    optionsLoading.value = true
    const result = await runAction(error, () => api.listServerOptions(module))
    optionsLoading.value = false
    if (result.ok) {
      serverOptions.value = result.value
    }
  }

  /**
   * Loads the control panel modules a server can be given into `moduleOptions`, for the server form and the module filter.
   *
   * @returns Resolves when the request is over; a refusal is left in `error`.
   */
  const fetchModuleOptions = async (): Promise<void> => {
    const result = await runAction(error, () => api.listServerModules())
    if (result.ok) {
      moduleOptions.value = result.value
    }
  }

  /**
   * Loads all server groups from the API.
   *
   * @returns Resolves when the request is over; a refusal is left in `error`.
   */
  const fetchGroups = async (): Promise<void> => {
    loading.value = true
    const result = await runAction(error, api.listServerGroups)
    loading.value = false
    if (result.ok) {
      groups.value = result.value
    }
  }

  /**
   * Runs one mutating request under the action error and the field errors.
   *
   * @param task - The request to run.
   * @returns True when the API accepted it; false when refused (see `actionError`).
   */
  const mutate = async (task: () => Promise<void>): Promise<boolean> => {
    const result = await runAction(actionError, task, fieldErrors)
    return result.ok
  }

  /**
   * Creates a new server.
   *
   * @param payload - Server creation data.
   * @returns True when created; false when refused (see `actionError`).
   */
  const createServer = (payload: ServerPayload): Promise<boolean> => mutate(() => api.createServer(payload))

  /**
   * Updates an existing server.
   *
   * @param id - Server identifier.
   * @param payload - Updated server data.
   * @returns True when updated; false when refused (see `actionError`).
   */
  const updateServer = (id: number, payload: ServerPayload): Promise<boolean> =>
    mutate(() => api.updateServer(id, payload))

  /**
   * Deletes a server.
   *
   * @param id - Server identifier.
   * @returns True when deleted; false when refused (see `actionError`).
   */
  const deleteServer = (id: number): Promise<boolean> => mutate(() => api.deleteServer(id))

  /**
   * Tests the connection to a server and records its status.
   *
   * @param id - Server identifier.
   * @returns The test result DTO, or null when the request itself was refused (see `actionError`).
   */
  const testConnection = async (id: number): Promise<TestConnectionResultDto | null> => {
    const result = await runAction(actionError, () => api.testServerConnection(id))
    return result.ok ? result.value : null
  }

  /**
   * Creates a new server group.
   *
   * @param payload - Group creation data.
   * @returns True when created; false when refused (see `actionError`).
   */
  const createGroup = (payload: ServerGroupPayload): Promise<boolean> =>
    mutate(() => api.createServerGroup(payload))

  /**
   * Updates an existing server group.
   *
   * @param id - Group identifier.
   * @param payload - Updated group data.
   * @returns True when updated; false when refused (see `actionError`).
   */
  const updateGroup = (id: number, payload: ServerGroupPayload): Promise<boolean> =>
    mutate(() => api.updateServerGroup(id, payload))

  /**
   * Deletes a server group.
   *
   * @param id - Group identifier.
   * @returns True when deleted; false when refused (see `actionError`).
   */
  const deleteGroup = (id: number): Promise<boolean> => mutate(() => api.deleteServerGroup(id))

  /**
   * Reads the plans and the images the virtual server platform behind a server offers, for the product form.
   *
   * @param id - Server id.
   * @returns The plans and the images, or null when refused (see `virtualServerError` and `virtualServerCode`).
   */
  const fetchVirtualServerCatalog = async (id: number): Promise<{ plans: VirtualServerPlanDto[]; images: VirtualServerImageDto[] } | null> => {
    virtualServerLoading.value = true
    const result = await runAction(
      virtualServerError,
      async () => ({ plans: await api.listVirtualServerPlans(id), images: await api.listVirtualServerImages(id) }),
      undefined,
      virtualServerCode,
    )
    virtualServerLoading.value = false
    return result.ok ? result.value : null
  }

  /**
   * Reads the locations the virtual server platform behind a server can create a server in, for the product form.
   *
   * @param id - Server id.
   * @returns The locations, or null when refused (a plugin with no location catalogue among them; see `virtualServerLocationsError`).
   */
  const fetchVirtualServerLocations = async (id: number): Promise<VirtualServerLocationDto[] | null> => {
    const result = await runAction(virtualServerLocationsError, () => api.listVirtualServerLocations(id))
    return result.ok ? result.value : null
  }

  /**
   * Reads the servers the virtual server platform behind a server holds, compared with the host's services. Read only.
   *
   * @param id - Server id.
   * @returns The comparison rows, or null when refused (see `virtualServerError` and `virtualServerCode`).
   */
  const fetchVirtualServerRemoteServers = async (id: number): Promise<VirtualServerReconciliationRowDto[] | null> => {
    virtualServerLoading.value = true
    const result = await runAction(virtualServerError, () => api.listVirtualServerRemoteServers(id), undefined, virtualServerCode)
    virtualServerLoading.value = false
    return result.ok ? result.value : null
  }

  /**
   * Reads the products the licence reseller account behind a server sells, for the product form.
   *
   * @param id - Server id.
   * @returns The products, or null when refused (see `licenceProductsError` and `licenceProductsCode`).
   */
  const fetchLicenceProducts = async (id: number): Promise<LicenceProductDto[] | null> => {
    const result = await runAction(licenceProductsError, () => api.listLicenceProducts(id), undefined, licenceProductsCode)
    return result.ok ? result.value : null
  }

  /**
   * Reads the products the certificate authority account behind a server sells, for the product form.
   *
   * @param id - Server id.
   * @returns The products, or null when refused (see `certificateProductsError` and `certificateProductsCode`).
   */
  const fetchCertificateProducts = async (id: number): Promise<CertificateProductDto[] | null> => {
    const result = await runAction(certificateProductsError, () => api.listCertificateProducts(id), undefined, certificateProductsCode)
    return result.ok ? result.value : null
  }

  /**
   * Reads the per-server fields a module's plugin declares, with what a server has saved for them.
   *
   * @param module - The module chosen on the form.
   * @param serverId - The server being edited; omitted for a new one.
   * @returns The fields in declared order, or null when refused (see `pluginSettingsError`).
   */
  const fetchPluginSettings = async (module: string, serverId?: number): Promise<ServerPluginSettingDto[] | null> => {
    const result = await runAction(pluginSettingsError, () => api.getServerPluginSettings(module, serverId))
    return result.ok ? result.value : null
  }

  return {
    servers,
    pageSize,
    totalCount,
    serverOptions,
    moduleOptions,
    groups,
    loading,
    optionsLoading,
    error,
    actionError,
    fieldErrors,
    virtualServerLoading,
    virtualServerError,
    virtualServerCode,
    virtualServerLocationsError,
    licenceProductsError,
    licenceProductsCode,
    certificateProductsError,
    certificateProductsCode,
    pluginSettingsError,
    fetchServers,
    fetchServerOptions,
    fetchModuleOptions,
    fetchGroups,
    createServer,
    updateServer,
    deleteServer,
    testConnection,
    createGroup,
    updateGroup,
    deleteGroup,
    fetchVirtualServerCatalog,
    fetchVirtualServerLocations,
    fetchVirtualServerRemoteServers,
    fetchLicenceProducts,
    fetchCertificateProducts,
    fetchPluginSettings,
  }
})
