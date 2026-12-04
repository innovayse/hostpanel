/**
 * Pinia store for admin services management: the service list with enriched client, domain and
 * pricing data, one service's detail, the per-section saves and the provisioning commands.
 *
 * Owns every request the service pages make and the sentence for a refusal, so the pages hold
 * no `catch`. A load puts its sentence in `error`; a mutation puts its sentence in `actionError`.
 */
import { defineStore } from 'pinia'
import { ref } from 'vue'
import { useServicesApi } from '@/composables/apis/useServicesApi'
import { errorCode, errorSentence } from '@/lib/errorHandler'
import { runAction } from '@/lib/runAction'
import type { CertificateDetailsDto } from '@/types/certificate'
import type { LicenceInfoDto } from '@/types/licence'
import type { PaginatedList } from '@/types/paginatedlist'
import {
  PanelEntryKind,
  PanelErrorCode,
  type AddExistingServicePayload,
  type PanelEntry,
  type ServiceAutomationPayload,
  type ServiceBillingTermsPayload,
  type ServiceDetail,
  type ServiceHostingAccountPayload,
  type ServiceListFilters,
  type ServiceListItem,
  type ServiceNotesPayload,
  type ServiceStatus,
  type ServiceSyncResult,
} from '@/types/service'
import { DEFAULT_PAGE_SIZE, LOOKUP_PAGE_SIZE } from '@/lib/limits'

/** Loads and changes services. */
export const useServicesStore = defineStore('services', () => {
  const api = useServicesApi()

  /** Loaded services list for the current page. */
  const services = ref<ServiceListItem[]>([])

  /** Items per page. */
  const pageSize = ref(DEFAULT_PAGE_SIZE)

  /** Total number of matching items across all pages. */
  const totalCount = ref(0)

  /** True while a load is in flight. */
  const loading = ref(false)

  /** Sentence for the last failed load, null when none. */
  const error = ref<string | null>(null)

  /** Service detail currently viewed, null until loaded. */
  const current = ref<ServiceDetail | null>(null)

  /** Sentence for the last failed save or provisioning command, null when none. */
  const actionError = ref<string | null>(null)

  /** Sentence for the last refused read of the login details, kept apart so it never replaces the sign on sentence. */
  const loginDetailsError = ref<string | null>(null)

  /** Per-field messages of the last refused save, keyed by camelCase field name. */
  const fieldErrors = ref<Record<string, string>>({})

  /** Machine-readable code of the last refused add of an existing account (an `AddExistingRefusal` when it can be confirmed), null otherwise. */
  const addExistingCode = ref<string | null>(null)

  /** What the last panel sync did about each field, null until one ran and after it is cleared. */
  const syncResult = ref<ServiceSyncResult | null>(null)

  /** The licence the viewed service holds as the vendor last reported it, null until read, after a refused read and after it is cleared. */
  const licence = ref<LicenceInfoDto | null>(null)

  /** True while the licence is being read or rebound. */
  const licenceLoading = ref(false)

  /** Sentence for the last refused licence read or rebind, null when none. */
  const licenceError = ref<string | null>(null)

  /** Machine-readable code of the last refused licence read or rebind, null when none. */
  const licenceCode = ref<string | null>(null)

  /** The certificate the viewed service holds as the platform last recorded it, null until read, after a refused read and after it is cleared. */
  const certificate = ref<CertificateDetailsDto | null>(null)

  /** True while the certificate is being read or acted on. */
  const certificateLoading = ref(false)

  /** Sentence for the last refused certificate read or action, null when none. */
  const certificateError = ref<string | null>(null)

  /** Machine-readable code of the last refused certificate read or action, null when none. */
  const certificateCode = ref<string | null>(null)

  /**
   * Loads one page of services. The page, the search and the filters come from the list's address, so the store keeps
   * no copy of them.
   *
   * @param page - Page to load, 1-based.
   * @param filters - The search text and the status, product and billing cycle filters; empty for none.
   * @returns True when loaded; false when refused (see `error`).
   */
  const fetchAll = async (page: number, filters: ServiceListFilters = {}): Promise<boolean> => {
    loading.value = true
    const result = await runAction(error, () =>
      api.listServices({ ...filters, page, pageSize: pageSize.value }),
    )
    loading.value = false
    if (result.ok) {
      services.value = result.value.items
      totalCount.value = result.value.totalCount
    }
    return result.ok
  }

  /**
   * Fetches one page of a client's services without touching the shared list state.
   *
   * @param clientId - The client identifier to filter by.
   * @param pageNumber - Page, 1-based.
   * @param size - Items per page.
   * @param filters - The search text and the status, product and billing cycle filters; empty for none.
   * @returns The page, or null when refused (see `error`).
   */
  const fetchClientPage = async (
    clientId: number | string,
    pageNumber: number,
    size: number,
    filters: ServiceListFilters = {},
  ): Promise<PaginatedList<ServiceListItem> | null> => {
    loading.value = true
    const result = await runAction(error, () =>
      api.listServices({ ...filters, clientId, page: pageNumber, pageSize: size }),
    )
    loading.value = false
    return result.ok ? result.value : null
  }

  /**
   * Loads one service's detail into `current`.
   *
   * @param id - Service primary key.
   * @returns True when loaded; false when refused (see `error`).
   */
  const fetchById = async (id: number | string): Promise<boolean> => {
    loading.value = true
    const result = await runAction(error, () => api.getService(id))
    loading.value = false
    if (result.ok) {
      current.value = result.value
    }
    return result.ok
  }

  /**
   * Loads a client's services for the service switcher. A failure leaves the list empty and
   * is not shown: the page works without the switcher.
   *
   * @param clientId - The client identifier.
   * @returns The client's services; empty when the call failed.
   */
  const fetchClientServices = async (clientId: number | string): Promise<ServiceListItem[]> => {
    /** Throwaway error ref: the switcher is optional, so its failure is deliberately silent. */
    const quiet = ref<string | null>(null)
    const result = await runAction(quiet, () => api.listServices({ clientId, page: 1, pageSize: LOOKUP_PAGE_SIZE }))
    return result.ok ? result.value.items : []
  }

  /**
   * Loads the hosting packages the service's server offers, for the change package dialog. A panel that cannot list its packages is
   * not an error here: the dialog then asks for the name by hand, so a refusal is deliberately silent.
   *
   * @param id - Service primary key.
   * @returns The package names; empty when the panel cannot list them or the call failed.
   */
  const fetchPackages = async (id: number | string): Promise<string[]> => {
    /** Throwaway error ref: the listing is optional, so its refusal is not shown. */
    const quiet = ref<string | null>(null)
    const result = await runAction(quiet, () => api.listPackages(id))
    return result.ok ? result.value.names : []
  }

  /**
   * Runs one mutating request, capturing a refusal into `actionError`.
   *
   * @param task - The request to run.
   * @returns True when the API accepted it; false when refused.
   */
  const mutate = async (task: () => Promise<unknown>): Promise<boolean> =>
    (await runAction(actionError, task, fieldErrors)).ok

  /**
   * Saves what a service is billed.
   *
   * @param id - Service primary key.
   * @param payload - The billing terms.
   * @returns True when saved; false when refused (see `actionError` and `fieldErrors`).
   */
  const updateBillingTerms = (id: number | string, payload: ServiceBillingTermsPayload): Promise<boolean> =>
    mutate(() => api.updateBillingTerms(id, payload))

  /**
   * Adds a service for a hosting account that already exists on a server.
   *
   * @param payload - The client, product, billing terms and account.
   * @returns True when added; false when refused (see `actionError`, `fieldErrors` and `addExistingCode`).
   */
  const addExisting = async (payload: AddExistingServicePayload): Promise<boolean> =>
    (await runAction(actionError, () => api.addExistingService(payload), fieldErrors, addExistingCode)).ok

  /**
   * Saves the hosting account record of a service.
   *
   * @param id - Service primary key.
   * @param payload - The hosting account details.
   * @returns True when saved; false when refused (see `actionError` and `fieldErrors`).
   */
  const updateHostingAccount = (id: number | string, payload: ServiceHostingAccountPayload): Promise<boolean> =>
    mutate(() => api.updateHostingAccount(id, payload))

  /**
   * Saves the suspension hold and the end-of-cycle termination of a service.
   *
   * @param id - Service primary key.
   * @param payload - The automation settings.
   * @returns True when saved; false when refused (see `actionError` and `fieldErrors`).
   */
  const updateAutomation = (id: number | string, payload: ServiceAutomationPayload): Promise<boolean> =>
    mutate(() => api.updateAutomation(id, payload))

  /**
   * Saves the admin notes of a service.
   *
   * @param id - Service primary key.
   * @param payload - The notes.
   * @returns True when saved; false when refused (see `actionError` and `fieldErrors`).
   */
  const updateNotes = (id: number | string, payload: ServiceNotesPayload): Promise<boolean> =>
    mutate(() => api.updateNotes(id, payload))

  /**
   * Moves a service to another status.
   *
   * @param id - Service primary key.
   * @param status - The status asked for.
   * @returns True when moved; false when refused (see `actionError`).
   */
  const changeStatus = (id: number | string, status: ServiceStatus): Promise<boolean> =>
    mutate(() => api.changeStatus(id, { status }))

  /**
   * Corrects the termination date of a terminated service.
   *
   * @param id - Service primary key.
   * @param terminatedAt - ISO 8601 date the service really ended.
   * @returns True when saved; false when refused (see `actionError`).
   */
  const correctTerminationDate = (id: number | string, terminatedAt: string): Promise<boolean> =>
    mutate(() => api.correctTerminationDate(id, { terminatedAt }))

  /**
   * Finds the way into a service's control panel: the single sign on address the panel issues, or, when the serving plugin
   * says it cannot sign anybody in (it answers `PANEL_OPERATION_NOT_SUPPORTED`), the details to sign in by hand. Whatever
   * else refuses, and a panel that offers neither, leave the API's own sentence about the sign on in `actionError`.
   *
   * @param id - Service primary key.
   * @returns The way in, or null when refused (see `actionError`).
   */
  const fetchPanelEntry = async (id: number | string): Promise<PanelEntry | null> => {
    actionError.value = null
    try {
      const { url } = await api.getPanelLoginUrl(id)
      return { kind: PanelEntryKind.SignedIn, url }
    } catch (cause) {
      const sentence = errorSentence(cause)
      if (errorCode(cause) === PanelErrorCode.OperationNotSupported) {
        const details = await runAction(loginDetailsError, () => api.getPanelLoginDetails(id))
        if (details.ok) {
          return { kind: PanelEntryKind.LoginDetails, details: details.value }
        }
      }
      actionError.value = sentence
      return null
    }
  }

  /**
   * Reads the licence a service holds, live from the vendor, into `licence`. A refused read clears `licence`.
   *
   * @param id - Service primary key.
   * @returns True when read; false when refused (see `licenceError` and `licenceCode`).
   */
  const fetchLicence = async (id: number | string): Promise<boolean> => {
    licenceLoading.value = true
    const result = await runAction(licenceError, () => api.getLicence(id), undefined, licenceCode)
    licenceLoading.value = false
    licence.value = result.ok ? result.value : null
    return result.ok
  }

  /**
   * Binds the service's licence to another address.
   *
   * @param id - Service primary key.
   * @param binding - The new IP address or hostname.
   * @returns True when rebound; false when refused (see `licenceError` and `licenceCode`).
   */
  const rebindLicence = async (id: number | string, binding: string): Promise<boolean> => {
    licenceLoading.value = true
    const result = await runAction(licenceError, () => api.rebindLicence(id, { binding }), undefined, licenceCode)
    licenceLoading.value = false
    if (result.ok) {
      licence.value = result.value
    }
    return result.ok
  }

  /**
   * Forgets the last refused licence request, so a dialog opens without the previous sentence.
   *
   * @returns Nothing.
   */
  const clearLicenceError = (): void => {
    licenceError.value = null
    licenceCode.value = null
  }

  /**
   * Forgets the licence read, so another service's page starts clean.
   *
   * @returns Nothing.
   */
  const clearLicence = (): void => {
    licence.value = null
    clearLicenceError()
  }

  /**
   * Runs one certificate request and keeps the certificate it answers with.
   *
   * @param call - The request.
   * @param keepOnRefusal - Whether a refusal leaves the certificate in place (an action) or clears it (a read).
   * @returns True when accepted; false when refused (see `certificateError` and `certificateCode`).
   */
  const runCertificate = async (call: () => Promise<CertificateDetailsDto>, keepOnRefusal: boolean): Promise<boolean> => {
    certificateLoading.value = true
    const result = await runAction(certificateError, call, undefined, certificateCode)
    certificateLoading.value = false
    if (result.ok) {
      certificate.value = result.value
    } else if (!keepOnRefusal) {
      certificate.value = null
    }
    return result.ok
  }

  /**
   * Reads the certificate a service holds into `certificate`. A refused read clears `certificate`.
   *
   * @param id - Service primary key.
   * @returns True when read; false when refused (see `certificateError` and `certificateCode`).
   */
  const fetchCertificate = (id: number | string): Promise<boolean> => runCertificate(() => api.getCertificate(id), false)

  /**
   * Asks the authority where the certificate stands.
   *
   * @param id - Service primary key.
   * @returns True when read; false when refused.
   */
  const refreshCertificate = (id: number | string): Promise<boolean> => runCertificate(() => api.refreshCertificate(id), true)

  /**
   * Orders a new certificate in place of an issued or expired one.
   *
   * @param id - Service primary key.
   * @returns True when the renewal was started; false when refused.
   */
  const renewCertificate = (id: number | string): Promise<boolean> => runCertificate(() => api.renewCertificate(id), true)

  /**
   * Cancels an order that is not issued yet.
   *
   * @param id - Service primary key.
   * @returns True when cancelled; false when refused.
   */
  const cancelCertificate = (id: number | string): Promise<boolean> => runCertificate(() => api.cancelCertificate(id), true)

  /**
   * Revokes the issued certificate. It cannot be undone; the request carries the confirmation the API demands.
   *
   * @param id - Service primary key.
   * @returns True when revoked; false when refused.
   */
  const revokeCertificate = (id: number | string): Promise<boolean> =>
    runCertificate(() => api.revokeCertificate(id, { confirm: true }), true)

  /**
   * Forgets the last refused certificate request, so a dialog opens without the previous sentence.
   *
   * @returns Nothing.
   */
  const clearCertificateError = (): void => {
    certificateError.value = null
    certificateCode.value = null
  }

  /**
   * Forgets the certificate read, so another service's page starts clean.
   *
   * @returns Nothing.
   */
  const clearCertificate = (): void => {
    certificate.value = null
    clearCertificateError()
  }

  /**
   * Provisions a pending service on the hosting server.
   *
   * @param id - Service primary key.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const provision = (id: number | string): Promise<boolean> => mutate(() => api.provisionService(id))

  /**
   * Changes the hosting account password via the provisioning server.
   *
   * @param id - Service primary key.
   * @param newPassword - The new password.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const changePassword = (id: number | string, newPassword: string): Promise<boolean> =>
    mutate(() => api.changePassword(id, newPassword))

  /**
   * Changes the hosting package via the provisioning server.
   *
   * @param id - Service primary key.
   * @param newPackage - The new package name.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const changePackage = (id: number | string, newPackage: string): Promise<boolean> =>
    mutate(() => api.changePackage(id, newPackage))

  /**
   * Reinstalls the hosting account from its package via the provisioning server.
   *
   * @param id - Service primary key.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const reinstall = (id: number | string): Promise<boolean> =>
    mutate(() => api.reinstallService(id))

  /**
   * Reconciles a service with its hosting panel and keeps what was done in `syncResult`. The platform is the source of
   * truth: its status and package are applied to the panel, the password too when asked, and the panel's IP address is
   * recorded on the service.
   *
   * @param id - Service primary key.
   * @param pushPassword - Whether the stored password is also set on the panel.
   * @returns True when the panel was read and compared; false when refused (see `actionError`).
   */
  const syncWithPanel = async (id: number | string, pushPassword: boolean): Promise<boolean> => {
    syncResult.value = null
    const result = await runAction(actionError, () => api.syncServiceWithPanel(id, { pushPassword }), fieldErrors)
    if (result.ok) {
      syncResult.value = result.value
    }
    return result.ok
  }

  /**
   * Forgets the result of the last panel sync, so the next dialog starts clean.
   *
   * @returns Nothing.
   */
  const clearSyncResult = (): void => {
    syncResult.value = null
  }

  /**
   * Suspends a service.
   *
   * @param id - Service primary key.
   * @param reason - Reason recorded with the suspension.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const suspend = (id: number | string, reason: string): Promise<boolean> =>
    mutate(() => api.suspendService(id, { reason }))

  /**
   * Cuts the power of a virtual server service at once.
   *
   * @param id - Service primary key.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const forcePowerOff = (id: number | string): Promise<boolean> => mutate(() => api.forcePowerOffService(id))

  /**
   * Unsuspends a service.
   *
   * @param id - Service primary key.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const unsuspend = (id: number | string): Promise<boolean> => mutate(() => api.unsuspendService(id))

  /**
   * Terminates a service.
   *
   * @param id - Service primary key.
   * @param reason - Reason recorded with the termination.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const terminate = (id: number | string, reason: string): Promise<boolean> =>
    mutate(() => api.terminateService(id, { reason }))

  /**
   * Ends a running free trial now and moves the service to paid billing.
   *
   * @param id - Service primary key.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const convertTrial = (id: number | string): Promise<boolean> => mutate(() => api.convertTrial(id))

  /**
   * Ends a free trial without turning it into a paid service.
   *
   * @param id - Service primary key.
   * @returns True when accepted; false when refused (see `actionError`).
   */
  const terminateTrial = (id: number | string): Promise<boolean> => mutate(() => api.terminateTrial(id))

  return {
    services, current, pageSize, totalCount, loading, error, actionError, fieldErrors, addExistingCode, syncResult,
    licence, licenceLoading, licenceError, licenceCode, fetchLicence, rebindLicence, clearLicence, clearLicenceError,
    certificate, certificateLoading, certificateError, certificateCode,
    fetchCertificate, refreshCertificate, renewCertificate, cancelCertificate, revokeCertificate, clearCertificate, clearCertificateError,
    fetchAll, fetchClientPage, fetchById, fetchClientServices,
    addExisting, updateBillingTerms, updateHostingAccount, updateAutomation, updateNotes, changeStatus, correctTerminationDate,
    fetchPanelEntry, provision, changePassword, changePackage, reinstall, fetchPackages, syncWithPanel, clearSyncResult, suspend, forcePowerOff, unsuspend, terminate, convertTrial, terminateTrial,
  }
})
