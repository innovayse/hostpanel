/**
 * Pinia store for managing one hosting service from `pages/services/[id]/index.vue`
 * and `pages/services/[id]/setup.vue`.
 *
 * Owns every in-flight flag, success flag and refusal sentence for the service actions
 * (password change, cancellation, related invoices, control-panel sign-in, first-time setup),
 * so the pages render them and never wrap an API call in their own try/catch. URLs and
 * transport belong to {@link useClientApi}.
 *
 * @module stores/servicemanagement
 */

import { defineStore } from 'pinia'
import { useClientApi } from '~/composables/apis/useClientApi'
import { useClientStore } from '~/stores/client'
import { usePortalSummaryStore } from '~/stores/portalSummary'
import { ActionOutcome } from '~/types/actionoutcome'
import type { CancellationStatus } from '~/types/cancellationstatus'
import type { CancellationType } from '~/types/cancellationtype'
import type { HostingInfo } from '~/types/hostinginfo'
import type { ClientService } from '~/types/clientservice'
import type { PanelLoginDetails } from '~/types/panellogindetails'
import type { ProductLocation } from '~/types/productlocation'
import type { ServiceInvoice } from '~/types/serviceinvoice'
import type { ServiceInvoices } from '~/types/serviceinvoices'
import { apiErrorCode, apiErrorMessage, PortalErrorCode } from '~/lib/errorHandler'

/**
 * Service-management state for the service pages.
 *
 * @returns The state and the actions that change it.
 */
export const useServiceManagementStore = defineStore('serviceManagement', () => {
  const api = useClientApi()

  /** The service on screen; null until {@link loadService} or after a failed read. */
  const service = ref<ClientService | null>(null)
  /** True while the service is being read. */
  const serviceLoading = ref(false)
  /** The sentence for the last failed service read; empty when there is none to show. */
  const serviceError = ref('')
  /** Whether the last service read was refused because the client has no such service. */
  const serviceNotFound = ref(false)

  /** Nameservers and certificate of the service; empty until {@link loadHostingInfo}. */
  const hostingInfo = ref<HostingInfo>({ nameservers: [], ssl: null })

  /** Whether a cancellation is pending on the service; "not pending" until {@link loadCancellationStatus}. */
  const cancelStatus = ref<CancellationStatus>({ pending: false })

  /** True while a password change is in flight. */
  const passwordChanging = ref(false)
  /** True once the password change was accepted. */
  const passwordSuccess = ref(false)
  /** The sentence for the last refused password change; empty when there is nothing to report. */
  const passwordError = ref('')

  /** The id of the service whose trial upgrade is in flight; null when none is. */
  const upgradingTrialId = ref<number | null>(null)
  /** The id of the service whose trial was just ended in favour of paid billing; null when none was. */
  const upgradedTrialId = ref<number | null>(null)
  /** The API's sentence for the last refused trial upgrade, with the service it belongs to; null when none. */
  const upgradeTrialError = ref<{ serviceId: number, message: string } | null>(null)

  /** True while a reinstall request is in flight. */
  const reinstalling = ref(false)

  /** True once the panel accepted the reinstall of the service on screen. */
  const reinstallSuccess = ref(false)

  /** The API's sentence for the last refused reinstall; empty when none. */
  const reinstallError = ref('')

  /** True while a cancellation request is in flight. */
  const cancelSubmitting = ref(false)
  /** The sentence for the last refused cancellation; empty when there is nothing to report. */
  const cancelError = ref('')
  /** True once the cancellation request was accepted. */
  const cancelDone = ref(false)

  /** True while a withdrawal of the open cancellation is in flight. */
  const withdrawing = ref(false)
  /** The sentence for the last refused withdrawal; empty when there is nothing to report. */
  const withdrawError = ref('')

  /** Invoices raised against the service. */
  const relatedInvoices = ref<ServiceInvoice[]>([])
  /**
   * How many of the client's invoices carry no service link on any line. Reported beside the
   * list because an empty list only means "nothing is recorded against this service".
   */
  const unattributedInvoices = ref(0)
  /** True while the invoice list is loading. */
  const invoicesLoading = ref(true)
  /** True once the invoice list was read successfully. */
  const invoicesLoaded = ref(false)
  /** The sentence for the last failed invoice read; null when there is nothing to report. */
  const invoicesError = ref<string | null>(null)

  /** True while the automatic control-panel sign-in is in flight. */
  const ssoLoading = ref(false)
  /** Why the last automatic control-panel sign-in failed; empty when there is nothing to report. */
  const ssoError = ref('')
  /** The panel's sign in page and the account's details, set when the serving plugin cannot sign anybody in; null while there is nothing to show. */
  const panelLogin = ref<PanelLoginDetails | null>(null)
  /** The code of the last refused control-panel sign-in; empty when there is none or the answer carried no code. */
  const ssoErrorCode = ref('')

  /** True while first-time setup is in flight. */
  const setupSubmitting = ref(false)
  /** The sentence for the last refused setup; empty when there is nothing to report. */
  const setupError = ref('')
  /** The sentence for a setup refused because of the username, which another username solves; empty otherwise. */
  const setupUsernameError = ref('')

  /**
   * Clears everything left by a previous service, called when a service page opens.
   *
   * @returns Nothing.
   */
  const reset = (): void => {
    service.value = null
    serviceLoading.value = false
    serviceError.value = ''
    serviceNotFound.value = false
    hostingInfo.value = { nameservers: [], ssl: null }
    cancelStatus.value = { pending: false }
    passwordChanging.value = false
    passwordSuccess.value = false
    passwordError.value = ''
    reinstallSuccess.value = false
    reinstallError.value = ''
    upgradingTrialId.value = null
    upgradedTrialId.value = null
    upgradeTrialError.value = null
    cancelSubmitting.value = false
    cancelError.value = ''
    cancelDone.value = false
    withdrawing.value = false
    withdrawError.value = ''
    relatedInvoices.value = []
    unattributedInvoices.value = 0
    invoicesLoading.value = true
    invoicesLoaded.value = false
    invoicesError.value = null
    ssoLoading.value = false
    ssoError.value = ''
    panelLogin.value = null
    ssoErrorCode.value = ''
    setupSubmitting.value = false
    clearSetupError()
  }

  /** Forgets why the last setup was refused, once the reader changes what they typed. */
  const clearSetupError = (): void => {
    setupError.value = ''
    setupUsernameError.value = ''
  }

  /**
   * Reads one service.
   *
   * @param serviceId - Service id.
   * @param keepCurrent - Keep the service on screen while it is read again, for a refresh after a change.
   * @returns The service; null when it could not be read ({@link serviceError} holds the sentence).
   */
  const loadService = async (serviceId: string, keepCurrent = false): Promise<ClientService | null> => {
    serviceLoading.value = true
    serviceError.value = ''
    serviceNotFound.value = false
    if (!keepCurrent) {
      service.value = null
    }
    try {
      service.value = await api.fetchService(serviceId)
    } catch (e: unknown) {
      serviceError.value = apiErrorMessage(e)
      serviceNotFound.value = apiErrorCode(e) === PortalErrorCode.ServiceNotFound
    } finally {
      serviceLoading.value = false
    }
    return service.value
  }

  /**
   * Reads the service's nameservers and certificate. These are optional extras, so a failure
   * leaves the empty default and the page renders "not available".
   *
   * @param serviceId - Service id.
   * @returns Nothing.
   */
  const loadHostingInfo = async (serviceId: string): Promise<void> => {
    try {
      hostingInfo.value = await api.fetchHostingInfo(serviceId)
    } catch {
      hostingInfo.value = { nameservers: [], ssl: null }
    }
  }

  /**
   * Reads whether a cancellation is pending. A failure leaves "not pending": the banner is an
   * optional extra and the cancel action itself is refused by the API when it cannot proceed.
   *
   * @param serviceId - Service id.
   * @returns Nothing.
   */
  const loadCancellationStatus = async (serviceId: string): Promise<void> => {
    try {
      cancelStatus.value = await api.fetchCancellationStatus(serviceId)
    } catch {
      cancelStatus.value = { pending: false }
    }
  }

  /**
   * Ends a service's free trial early and starts paid billing, then reads the services again. A second call
   * while one is in flight does nothing.
   *
   * @param serviceId - Service id.
   * @returns How the attempt ended; on failure {@link upgradeTrialError} holds the sentence to show.
   */
  const upgradeTrial = async (serviceId: number): Promise<ActionOutcome> => {
    if (upgradingTrialId.value !== null) {
      return ActionOutcome.Failed
    }
    upgradingTrialId.value = serviceId
    upgradeTrialError.value = null
    upgradedTrialId.value = null
    try {
      await api.upgradeTrial(String(serviceId))
    } catch (e: unknown) {
      upgradeTrialError.value = { serviceId, message: apiErrorMessage(e) }
      upgradingTrialId.value = null
      return ActionOutcome.Failed
    }
    upgradedTrialId.value = serviceId
    if (service.value?.id === serviceId) {
      await loadService(String(serviceId), true)
    }
    await useClientStore().fetchServices(true)
    upgradingTrialId.value = null
    return ActionOutcome.Succeeded
  }

  /**
   * Reinstalls the account of a service from its package; the panel wipes its data.
   *
   * @param serviceId - Service id.
   * @returns How the attempt ended; on failure {@link reinstallError} holds the sentence to show.
   */
  const reinstall = async (serviceId: string): Promise<ActionOutcome> => {
    reinstallError.value = ''
    reinstalling.value = true
    try {
      await api.reinstallService(serviceId)
      reinstallSuccess.value = true
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      reinstallError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      reinstalling.value = false
    }
  }

  /**
   * Changes the control-panel password on a service.
   *
   * @param serviceId - Service id.
   * @param password - The new password.
   * @returns How the attempt ended; on failure {@link passwordError} holds the sentence to show.
   */
  const changePassword = async (serviceId: string, password: string): Promise<ActionOutcome> => {
    passwordError.value = ''
    passwordChanging.value = true
    try {
      await api.changeServicePassword(serviceId, password)
      passwordSuccess.value = true
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      passwordError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      passwordChanging.value = false
    }
  }

  /**
   * Reads everything a cancellation, or its withdrawal, changes: the cancellation status and the service of the page, and the
   * list of services the next time it opens.
   *
   * @param serviceId - Service id.
   * @returns Nothing; the outcome is read from the state.
   */
  const reloadCancelled = async (serviceId: string): Promise<void> => {
    useClientStore().servicesLoaded = false
    await Promise.all([loadCancellationStatus(serviceId), loadService(serviceId, true)])
  }

  /**
   * Requests cancellation of a service, then reads it again: an immediate one has ended the service by then, so the page
   * must not go on offering what the account no longer has (#1740).
   *
   * @param serviceId - Service id.
   * @param type - When the cancellation takes effect.
   * @param reason - Free-text reason from the customer.
   * @returns How the attempt ended; on failure {@link cancelError} holds the sentence to show.
   */
  const cancelService = async (
    serviceId: string,
    type: CancellationType,
    reason: string
  ): Promise<ActionOutcome> => {
    cancelError.value = ''
    cancelSubmitting.value = true
    try {
      await api.cancelService(serviceId, { type, reason })
      await reloadCancelled(serviceId)
      cancelDone.value = true
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      cancelError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      cancelSubmitting.value = false
    }
  }

  /**
   * Withdraws the open end-of-billing-period cancellation of a service, then reads the cancellation status and the service again so
   * the screen shows it renewing as before.
   *
   * @param serviceId - Service id.
   * @returns How the attempt ended; on failure {@link withdrawError} holds the sentence to show.
   */
  const withdrawCancellation = async (serviceId: string): Promise<ActionOutcome> => {
    withdrawError.value = ''
    withdrawing.value = true
    try {
      await api.withdrawCancellation(serviceId)
    } catch (e: unknown) {
      withdrawError.value = apiErrorMessage(e)
      withdrawing.value = false
      return ActionOutcome.Failed
    }
    cancelDone.value = false
    await reloadCancelled(serviceId)
    withdrawing.value = false
    return ActionOutcome.Succeeded
  }

  /**
   * Reads the invoices raised against a service, once.
   *
   * The failure is kept in {@link invoicesError} rather than swallowed, so the page never claims
   * "no invoices" without evidence.
   *
   * @param serviceId - Service id.
   * @returns Nothing; the outcome is read from the state.
   */
  const loadInvoices = async (serviceId: string): Promise<void> => {
    if (invoicesLoaded.value) {
      return
    }
    invoicesLoading.value = true
    invoicesError.value = null
    try {
      const result = await api.fetchServiceInvoices<ServiceInvoices>(serviceId)
      relatedInvoices.value = result.invoices
      unattributedInvoices.value = result.unattributedInvoiceCount
      invoicesLoaded.value = true
    } catch (e: unknown) {
      invoicesError.value = apiErrorMessage(e)
      relatedInvoices.value = []
      unattributedInvoices.value = 0
    } finally {
      invoicesLoading.value = false
    }
  }

  /**
   * Asks the API for a one-time control-panel sign-in address.
   *
   * @param serviceId - Service id.
   * @returns The address to open, or null when none could be obtained
   * ({@link ssoError} holds the sentence to show). A call made while one is in flight returns null.
   */
  const fetchPanelUrl = async (serviceId: string): Promise<string | null> => {
    if (ssoLoading.value) {
      return null
    }
    ssoLoading.value = true
    ssoError.value = ''
    ssoErrorCode.value = ''
    panelLogin.value = null
    try {
      const { url } = await api.fetchPanelSsoUrl(serviceId)
      // An empty address would open a blank tab, which reads as a panel that failed to load.
      if (!url) {
        throw new Error('No control-panel address was returned.')
      }
      return url
    } catch (e: unknown) {
      ssoError.value = apiErrorMessage(e)
      ssoErrorCode.value = apiErrorCode(e) ?? ''
      return null
    } finally {
      ssoLoading.value = false
    }
  }

  /**
   * Names the locations the service's product allows, for the service screen's location line.
   *
   * @param serviceId - Service id.
   * @returns The locations, in the product's order; empty when the product allows none or the read fails.
   */
  const fetchLocations = async (serviceId: string): Promise<ProductLocation[]> => {
    try {
      return await api.fetchServiceLocations(serviceId)
    } catch {
      return []
    }
  }

  /**
   * Reads how the client signs in by hand to a service's panel, for a panel whose serving plugin cannot issue a single sign-on
   * address. A refusal leaves the sign-on sentence in {@link ssoError} as it was, so a panel that offers neither still says why.
   *
   * @param serviceId - Service id.
   * @returns Nothing; the details are left in {@link panelLogin}.
   */
  const loadPanelLogin = async (serviceId: string): Promise<void> => {
    ssoLoading.value = true
    try {
      panelLogin.value = await api.fetchPanelLoginDetails(serviceId)
      ssoError.value = ''
    } catch {
      // The sign-on sentence already says why the panel cannot be opened; the details are only the way around it.
      panelLogin.value = null
    } finally {
      ssoLoading.value = false
    }
  }

  /**
   * Opens a service's control panel through the API, which is the only way in: the single sign-on address of whichever provider
   * serves the service's server, opened in a new tab, or, when that provider cannot sign anybody in, the panel's sign-in page and
   * the account's details in {@link panelLogin} for the screen to show. No panel's own page is guessed at here. The one place the
   * panel is opened, so every button that opens it behaves the same.
   *
   * @param serviceId - Service id.
   * @returns Nothing; a refusal leaves the API's own sentence in {@link ssoError} and opens nothing.
   */
  const openPanel = async (serviceId: string): Promise<void> => {
    const url = await fetchPanelUrl(serviceId)
    if (url) {
      window.open(url, '_blank', 'noopener')
      return
    }
    if (ssoErrorCode.value === PortalErrorCode.PanelOperationNotSupported) {
      await loadPanelLogin(serviceId)
    }
  }

  /**
   * Closes the panel sign-in details.
   *
   * @returns Nothing.
   */
  const closePanelLogin = (): void => {
    panelLogin.value = null
  }

  /**
   * Address of the icon the plugin serving a service's panel ships.
   *
   * @param pluginId - Plugin id as its manifest declares it.
   * @param version - The plugin's version, as the API reports it next to the plugin.
   * @returns The same-origin address of the icon, for an `<img>`.
   */
  const panelIconUrl = (pluginId: string, version: string): string => api.panelPluginIconPath(pluginId, version)

  /**
   * Completes first-time setup on a newly provisioned service.
   *
   * On success the cached service list is marked stale so list pages refetch.
   *
   * @param serviceId - Service id.
   * @param data - Domain and control-panel credentials.
   * @returns How the attempt ended; on failure {@link setupUsernameError} holds the sentence when the username was refused,
   *          and {@link setupError} any other.
   */
  const setUpService = async (
    serviceId: string,
    data: Record<string, unknown>
  ): Promise<ActionOutcome> => {
    setupSubmitting.value = true
    clearSetupError()
    try {
      await api.setUpService(serviceId, data)
      useClientStore().servicesLoaded = false
      // The bell and the side menu count services waiting for setup; read them again in the background.
      void usePortalSummaryStore().refresh()
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      const code = apiErrorCode(e)
      const usernameRefused = code === PortalErrorCode.ProvisioningUsernameTaken || code === PortalErrorCode.PanelUsernameInvalid
      const target = usernameRefused ? setupUsernameError : setupError
      target.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      setupSubmitting.value = false
    }
  }

  return {
    service,
    serviceLoading,
    serviceError,
    serviceNotFound,
    hostingInfo,
    cancelStatus,
    loadService,
    fetchLocations,
    loadHostingInfo,
    loadCancellationStatus,
    passwordChanging,
    passwordSuccess,
    passwordError,
    upgradingTrialId,
    upgradedTrialId,
    upgradeTrialError,
    upgradeTrial,
    reinstalling,
    reinstallSuccess,
    reinstallError,
    reinstall,
    cancelSubmitting,
    cancelError,
    cancelDone,
    withdrawing,
    withdrawError,
    withdrawCancellation,
    relatedInvoices,
    unattributedInvoices,
    invoicesLoading,
    invoicesLoaded,
    invoicesError,
    ssoLoading,
    ssoError,
    panelLogin,
    setupSubmitting,
    setupError,
    setupUsernameError,
    reset,
    changePassword,
    cancelService,
    loadInvoices,
    fetchPanelUrl,
    openPanel,
    closePanelLogin,
    panelIconUrl,
    setUpService,
    clearSetupError
  }
})
