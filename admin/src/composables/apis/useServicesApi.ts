/**
 * Endpoints behind the services store: the service list, one service's detail, the per-section saves and the
 * provisioning commands that act on the hosting server.
 *
 * No state lives here; every function rejects with an `ApiError` carrying the problem+json body.
 */

import { buildQuery, useApi } from '@/composables/useApi'
import type { CertificateDetailsDto, CertificateRevokePayload } from '@/types/certificate'
import type { ExpiringTrial } from '@/types/expiringtrial'
import type { LicenceInfoDto, LicenceRebindPayload } from '@/types/licence'
import type { PaginatedList } from '@/types/paginatedlist'
import {
  type AddExistingServicePayload,
  type PanelLoginDetails,
  type ProvisioningReasonPayload,
  type ServiceAutomationPayload,
  type ServiceBillingTermsPayload,
  type ServiceDetail,
  type ServiceFilter,
  type ServiceHostingAccountPayload,
  type ServiceListItem,
  type ServiceNotesPayload,
  ServiceSection,
  type ServiceStatusPayload,
  type ServiceSyncPayload,
  type ServicePackagesDto,
  type ServiceSyncResult,
  type ServiceTerminationDatePayload,
} from '@/types/service'
import { ApiPath } from '@/lib/apiPaths'
import { HttpMethod } from '@/types/http'

/**
 * Endpoint functions for `/services` and `/provisioning`.
 *
 * @returns One typed function per endpoint.
 */
export const useServicesApi = () => {
  const { request } = useApi()

  /**
   * Lists services, one page.
   *
   * @param filter - Page, page size, owning client, search text, status, product and billing cycle and trial state.
   * @returns The page and the total count.
   */
  const listServices = (filter: ServiceFilter): Promise<PaginatedList<ServiceListItem>> =>
    request<PaginatedList<ServiceListItem>>(
      `${ApiPath.Services}${buildQuery({
        clientId: filter.clientId,
        page: filter.page,
        pageSize: filter.pageSize,
        search: filter.search,
        status: filter.status,
        productId: filter.productId,
        billingCycle: filter.billingCycle,
        trialStatus: filter.trialStatus,
      })}`,
    )

  /**
   * Lists the running trials that end within a week, soonest first.
   *
   * @param page - Page, 1-based.
   * @param pageSize - Items per page.
   * @returns The page and the total count.
   */
  const listExpiringTrials = (page: number, pageSize: number): Promise<PaginatedList<ExpiringTrial>> =>
    request<PaginatedList<ExpiringTrial>>(`${ApiPath.Services}/trials/expiring${buildQuery({ page, pageSize })}`)

  /**
   * Ends a running free trial now and moves the service to paid billing.
   *
   * @param id - Service id.
   * @returns Nothing.
   */
  const convertTrial = (id: number | string): Promise<void> =>
    request<void>(`${ApiPath.Services}/${id}/convert-trial`, { method: HttpMethod.Post })

  /**
   * Ends a free trial without turning it into a paid service, terminating the service.
   *
   * @param id - Service id.
   * @returns Nothing.
   */
  const terminateTrial = (id: number | string): Promise<void> =>
    request<void>(`${ApiPath.Services}/${id}/terminate-trial`, { method: HttpMethod.Post })

  /**
   * Reads one service.
   *
   * @param id - Service id.
   * @returns The service detail.
   */
  const getService = (id: number | string): Promise<ServiceDetail> => request<ServiceDetail>(`${ApiPath.Services}/${id}`)

  /**
   * PUTs one section of a service to its own endpoint.
   *
   * @param id - Service id.
   * @param section - The section's path segment.
   * @param payload - The section's fields.
   * @returns Nothing.
   */
  const putSection = (id: number | string, section: ServiceSection, payload: object): Promise<void> =>
    request<void>(`${ApiPath.Services}/${id}/${section}`, { method: HttpMethod.Put, body: JSON.stringify(payload) })

  /**
   * Saves what a service is billed.
   *
   * @param id - Service id.
   * @param payload - The billing terms.
   * @returns Nothing.
   */
  const updateBillingTerms = (id: number | string, payload: ServiceBillingTermsPayload): Promise<void> =>
    putSection(id, ServiceSection.Billing, payload)

  /**
   * Saves the hosting account record of a service.
   *
   * @param id - Service id.
   * @param payload - The hosting account details.
   * @returns Nothing.
   */
  const updateHostingAccount = (id: number | string, payload: ServiceHostingAccountPayload): Promise<void> =>
    putSection(id, ServiceSection.HostingAccount, payload)

  /**
   * Saves the suspension hold and the end-of-cycle termination of a service.
   *
   * @param id - Service id.
   * @param payload - The automation settings.
   * @returns Nothing.
   */
  const updateAutomation = (id: number | string, payload: ServiceAutomationPayload): Promise<void> =>
    putSection(id, ServiceSection.Automation, payload)

  /**
   * Saves the admin notes of a service.
   *
   * @param id - Service id.
   * @param payload - The notes.
   * @returns Nothing.
   */
  const updateNotes = (id: number | string, payload: ServiceNotesPayload): Promise<void> =>
    putSection(id, ServiceSection.Notes, payload)

  /**
   * Moves a service to another status.
   *
   * @param id - Service id.
   * @param payload - The status asked for.
   * @returns Nothing.
   */
  const changeStatus = (id: number | string, payload: ServiceStatusPayload): Promise<void> =>
    putSection(id, ServiceSection.Status, payload)

  /**
   * Corrects the termination date of a terminated service.
   *
   * @param id - Service id.
   * @param payload - The date the service really ended.
   * @returns Nothing.
   */
  const correctTerminationDate = (id: number | string, payload: ServiceTerminationDatePayload): Promise<void> =>
    putSection(id, ServiceSection.TerminationDate, payload)

  /**
   * Asks the provisioning server for a one-time control-panel login URL.
   *
   * @param id - Service id.
   * @returns The URL.
   */
  const getPanelLoginUrl = (id: number | string): Promise<{ url: string }> =>
    request<{ url: string }>(`${ApiPath.Provisioning}/${id}/panel-sso`)

  /**
   * Reads how a person signs in to the service's panel by hand (the panel's sign in page, the user name, the domain and the
   * server), for a panel that cannot issue a single sign on link. It never carries a password.
   *
   * @param id - Service id.
   * @returns The login details.
   */
  const getPanelLoginDetails = (id: number | string): Promise<PanelLoginDetails> =>
    request<PanelLoginDetails>(`${ApiPath.Provisioning}/${id}/panel-login`)

  /**
   * Provisions a pending service.
   *
   * @param id - Service id.
   * @returns Nothing.
   */
  const provisionService = (id: number | string): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/provision`, { method: HttpMethod.Post })

  /**
   * Changes the hosting account password.
   *
   * @param id - Service id.
   * @param newPassword - The new password.
   * @returns Nothing.
   */
  const changePassword = (id: number | string, newPassword: string): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/change-password`, { method: HttpMethod.Post, body: JSON.stringify({ newPassword }) })

  /**
   * Changes the hosting package.
   *
   * @param id - Service id.
   * @param newPackage - The new package name.
   * @returns Nothing.
   */
  const changePackage = (id: number | string, newPackage: string): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/change-package`, { method: HttpMethod.Post, body: JSON.stringify({ newPackage }) })

  /**
   * Reinstalls the hosting account from its package on the panel, keeping the account. Destructive.
   *
   * @param id - Service id.
   * @returns Nothing.
   */
  const reinstallService = (id: number | string): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/reinstall`, { method: HttpMethod.Post })

  /**
   * Lists the hosting packages the server of a provisioned service offers.
   *
   * @param id - Service id.
   * @returns The package names; the API refuses with a code when the panel cannot list them.
   */
  const listPackages = (id: number | string): Promise<ServicePackagesDto> =>
    request<ServicePackagesDto>(`${ApiPath.Provisioning}/${id}/packages`)

  /**
   * Reconciles a provisioned service with its hosting panel: the platform's status and package are applied to the
   * panel (the password too when asked) and the panel's IP address is recorded on the service.
   *
   * @param id - Service id.
   * @param payload - Whether the stored password is also set on the panel.
   * @returns What was done about each field.
   */
  const syncServiceWithPanel = (id: number | string, payload: ServiceSyncPayload): Promise<ServiceSyncResult> =>
    request<ServiceSyncResult>(`${ApiPath.AdminServices}/${id}/sync-panel`, { method: HttpMethod.Post, body: JSON.stringify(payload) })

  /**
   * Suspends a service.
   *
   * @param id - Service id.
   * @param payload - The reason recorded with the suspension.
   * @returns Nothing.
   */
  const suspendService = (id: number | string, payload: ProvisioningReasonPayload): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/suspend`, { method: HttpMethod.Post, body: JSON.stringify(payload) })

  /**
   * Cuts the power of a virtual server service at once, without a guest shutdown.
   *
   * @param id - Service id.
   * @returns Nothing.
   */
  const forcePowerOffService = (id: number | string): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/force-power-off`, { method: HttpMethod.Post })

  /**
   * Unsuspends a service.
   *
   * @param id - Service id.
   * @returns Nothing.
   */
  const unsuspendService = (id: number | string): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/unsuspend`, { method: HttpMethod.Post })

  /**
   * Terminates a service.
   *
   * @param id - Service id.
   * @param payload - The reason recorded with the termination.
   * @returns Nothing.
   */
  const terminateService = (id: number | string, payload: ProvisioningReasonPayload): Promise<void> =>
    request<void>(`${ApiPath.Provisioning}/${id}/terminate`, { method: HttpMethod.Post, body: JSON.stringify(payload) })

  /**
   * Adds a service for a hosting account that already exists on a server; nothing is provisioned.
   *
   * @param payload - The client, product, billing terms and account.
   * @returns The new service's id.
   */
  const addExistingService = (payload: AddExistingServicePayload): Promise<number> =>
    request<number>(`${ApiPath.Services}/existing`, { method: HttpMethod.Post, body: JSON.stringify(payload) })

  /**
   * Reads the licence a service holds, live from the vendor. Rejects with `SERVICE_NOT_LICENCE` for a service that is no licence,
   * `SERVICE_NOT_ACTIVE` before it is provisioned, and `SERVICE_LICENCE_UPSTREAM_FAILED` when the vendor does not answer. The
   * licence key is never part of the answer.
   *
   * @param id - Service id.
   * @returns The licence's product, binding, status and expiry.
   */
  const getLicence = (id: number | string): Promise<LicenceInfoDto> =>
    request<LicenceInfoDto>(`${ApiPath.Provisioning}/${id}/licence`)

  /**
   * Binds a service's licence to another address.
   *
   * @param id - Service id.
   * @param payload - The new address.
   * @returns The licence after the change.
   */
  const rebindLicence = (id: number | string, payload: LicenceRebindPayload): Promise<LicenceInfoDto> =>
    request<LicenceInfoDto>(`${ApiPath.Provisioning}/${id}/licence/rebind`, { method: HttpMethod.Post, body: JSON.stringify(payload) })

  /**
   * Reads the certificate a service holds as the platform last recorded it. Rejects with `SERVICE_NOT_CERTIFICATE` for a service
   * that is no certificate. The private key and the certificate request are never part of the answer.
   *
   * @param id - Service id.
   * @returns The certificate's status, product, names, domain checks, validity and references.
   */
  const getCertificate = (id: number | string): Promise<CertificateDetailsDto> =>
    request<CertificateDetailsDto>(`${ApiPath.AdminServices}/${id}/certificate`)

  /**
   * Asks the authority where the certificate stands and records the answer.
   *
   * @param id - Service id.
   * @returns The certificate after the read.
   */
  const refreshCertificate = (id: number | string): Promise<CertificateDetailsDto> =>
    request<CertificateDetailsDto>(`${ApiPath.AdminServices}/${id}/certificate/refresh`, { method: HttpMethod.Post })

  /**
   * Orders a new certificate in place of an issued or expired one.
   *
   * @param id - Service id.
   * @returns The certificate after the renewal was started.
   */
  const renewCertificate = (id: number | string): Promise<CertificateDetailsDto> =>
    request<CertificateDetailsDto>(`${ApiPath.AdminServices}/${id}/certificate/renew`, { method: HttpMethod.Post })

  /**
   * Cancels an order the authority has not issued yet.
   *
   * @param id - Service id.
   * @returns The certificate after the cancellation.
   */
  const cancelCertificate = (id: number | string): Promise<CertificateDetailsDto> =>
    request<CertificateDetailsDto>(`${ApiPath.AdminServices}/${id}/certificate/cancel`, { method: HttpMethod.Post })

  /**
   * Revokes an issued certificate. This cannot be undone, so the body must carry the confirmation.
   *
   * @param id - Service id.
   * @param payload - The confirmation.
   * @returns The certificate after the revocation.
   */
  const revokeCertificate = (id: number | string, payload: CertificateRevokePayload): Promise<CertificateDetailsDto> =>
    request<CertificateDetailsDto>(`${ApiPath.AdminServices}/${id}/certificate/revoke`, { method: HttpMethod.Post, body: JSON.stringify(payload) })

  return {
    addExistingService, listServices, listExpiringTrials, convertTrial, terminateTrial, getService, updateBillingTerms, updateHostingAccount, updateAutomation, updateNotes,
    changeStatus, correctTerminationDate, getPanelLoginUrl, getPanelLoginDetails,
    provisionService, changePassword, changePackage, reinstallService, listPackages, syncServiceWithPanel, suspendService, forcePowerOffService, unsuspendService, terminateService,
    getLicence, rebindLicence,
    getCertificate, refreshCertificate, renewCertificate, cancelCertificate, revokeCertificate,
  }
}
