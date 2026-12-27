/**
 * Endpoints under `/api/portal/client`: the signed-in client's own account and the four
 * collections hanging off it.
 *
 * This file is the list of what that backend area offers, and nothing else: no `ref`, no
 * `computed`, no caching, no error handling. Loading flags, cached results and error strings
 * live in `stores/client.ts`, which is the only intended caller.
 *
 * @module composables/apis/useClientApi
 */

import { apiFetch } from '~/composables/useApi'
import type { TrialStartRequest } from '~/types/trialstartrequest'
import type { ClientEmail } from '~/types/clientemail'
import type { ClientEmailSummary } from '~/types/clientemailsummary'
import type { PaginatedList } from '~/types/paginatedlist'
import type { TeamMember } from '~/types/teammember'
import type { InviteUserPayload } from '~/types/inviteuserpayload'
import type { PendingInvitation } from '~/types/pendinginvitation'
import type { AccountContact } from '~/types/accountcontact'
import type { AccountContactInput } from '~/types/accountcontactinput'
import type { SshAccess } from '~/types/sshaccess'
import type { SshKey } from '~/types/sshkey'
import type { ClientUser } from '~/types/clientuser'
import type { EmailChangeInput } from '~/types/emailchangeinput'
import type { ProfileUpdate } from '~/types/profileupdate'
import type { NotificationConsent } from '~/types/notificationconsent'
import type { NotificationConsentUpdate } from '~/types/notificationconsentupdate'
import type { ClientService } from '~/types/clientservice'
import type { ProductLocation } from '~/types/productlocation'
import type { ClientInvoice } from '~/types/clientinvoice'
import type { ClientDomain } from '~/types/clientdomain'
import type { ClientTicket } from '~/types/clientticket'
import type { PortalSummary } from '~/stores/portalSummary'
import type { CancellationStatus } from '~/types/cancellationstatus'
import type { CancellationType } from '~/types/cancellationtype'
import type { HostingInfo } from '~/types/hostinginfo'
import type { PanelLoginDetails } from '~/types/panellogindetails'
import type { ServicePlanChangeOption } from '~/types/serviceplanchangeoption'
import type { ServicePlanChangeResult } from '~/types/serviceplanchangeresult'
import { HttpMethod } from '~/types/httpmethod'
import type {
  ServerPowerAction,
  VirtualServerCapabilities,
  VirtualServerConsole,
  VirtualServerImage,
  VirtualServerSecret,
  VirtualServerUsage
} from '~/types/virtualserver'

/**
 * The `/api/portal/client` surface, one function per endpoint.
 *
 * @returns The client-area endpoint functions.
 */
export const useClientApi = () => {
  /**
   * Reads the signed-in client's profile.
   *
   * @returns The client profile.
   * @throws Whatever `apiFetch` throws: notably the `client_profile_not_found` answer for an
   * identity that has no client record. Callers decide what that means; this layer does not.
   */
  const fetchMe = (): Promise<ClientUser> =>
    apiFetch<ClientUser>('/api/portal/client/me')

  /**
   * Reads the counts the portal's bell and side menu show on every page.
   *
   * @returns The counts; a count the person's permissions do not cover is null.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchSummary = (): Promise<PortalSummary> =>
    apiFetch<PortalSummary>('/api/portal/client/summary')

  /**
   * Lists the client's hosting services.
   *
   * @returns Every service on the account.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchServices = (): Promise<ClientService[]> =>
    apiFetch<ClientService[]>('/api/portal/client/services')

  /**
   * Lists the client's invoices.
   *
   * @returns Every invoice on the account, paid and unpaid alike.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchInvoices = (): Promise<ClientInvoice[]> =>
    apiFetch<ClientInvoice[]>('/api/portal/client/invoices')

  /**
   * Lists the client's domains.
   *
   * @returns Every domain on the account.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchDomains = (): Promise<ClientDomain[]> =>
    apiFetch<ClientDomain[]>('/api/portal/client/domains')

  /**
   * Lists the client's support tickets.
   *
   * @returns Every ticket on the account, open and closed alike.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchTickets = (): Promise<ClientTicket[]> =>
    apiFetch<ClientTicket[]>('/api/portal/client/tickets')


  /**
   * Partially updates the signed-in client's profile; members left out keep their stored value.
   *
   * @param profile - The members to change, including the email preference flags.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const updateMe = (profile: ProfileUpdate): Promise<unknown> =>
    apiFetch('/api/portal/client/me', { method: HttpMethod.Patch, body: profile })

  /**
   * Reads the signed-in client's notification consents, one per kind of address.
   *
   * @returns The consents, including kinds that are not offered.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchNotificationConsents = (): Promise<NotificationConsent[]> =>
    apiFetch<NotificationConsent[]>('/api/portal/client/notification-consents')

  /**
   * Gives or withdraws the signed-in client's consent for one kind of address.
   *
   * @param update - The kind of address and whether consent is given.
   * @returns The consents as they are after the change.
   * @throws Whatever `apiFetch` throws.
   */
  const updateNotificationConsent = (update: NotificationConsentUpdate): Promise<NotificationConsent[]> =>
    apiFetch<NotificationConsent[]>('/api/portal/client/notification-consents', { method: HttpMethod.Put, body: update })

  /**
   * Asks to move the signed-in client's sign-in to a new address; a link goes to that address.
   *
   * @param input - The new address and the current password.
   * @returns Nothing the caller reads; success is the absence of a throw.
   * @throws Whatever `apiFetch` throws, a wrong password or an address in use included.
   */
  const startEmailChange = (input: EmailChangeInput): Promise<unknown> =>
    apiFetch('/api/portal/client/email-change', { method: HttpMethod.Post, body: input })

  /**
   * Makes an address change effective with the link's address and token. Every session of the
   * account ends with it, this one included.
   *
   * @param email - The new address from the link.
   * @param token - The token from the link.
   * @returns Nothing the caller reads; success is the absence of a throw.
   * @throws Whatever `apiFetch` throws, an invalid or expired link included.
   */
  const confirmEmailChange = (email: string, token: string): Promise<unknown> =>
    apiFetch('/api/portal/client/email-change/confirm', { method: HttpMethod.Post, body: { email, token } })

  /**
   * Reads the signed-in client's profile as a one-shot call.
   *
   * @returns The client profile.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchMeOnce = (): Promise<ClientUser> =>
    apiFetch<ClientUser>('/api/portal/client/me')

  /**
   * Reads the people who may sign in to this client account.
   *
   * @returns The team members.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchUsers = (): Promise<TeamMember[]> =>
    apiFetch<TeamMember[]>('/api/portal/client/users')

  /**
   * Invites somebody to this client account.
   *
   * @param invite - Email, names and the permissions to grant.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const inviteUser = (invite: InviteUserPayload): Promise<unknown> =>
    apiFetch('/api/portal/client/users/invite', { method: HttpMethod.Post, body: invite })

  /**
   * Reads the invitations to this client account that nobody has accepted yet.
   *
   * @returns The invitations.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchInvitations = (): Promise<PendingInvitation[]> =>
    apiFetch<PendingInvitation[]>('/api/portal/client/users/invitations')

  /**
   * Mails an invitation again with a new link.
   *
   * @param id - The invitation.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const resendInvitation = (id: number): Promise<unknown> =>
    apiFetch(`/api/portal/client/users/invitations/${id}/resend`, { method: HttpMethod.Post })

  /**
   * Withdraws an invitation.
   *
   * @param id - The invitation.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const cancelInvitation = (id: number): Promise<unknown> =>
    apiFetch(`/api/portal/client/users/invitations/${id}`, { method: HttpMethod.Delete })

  /**
   * Removes somebody's access to this client account.
   *
   * @param id - The user to remove.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const removeUser = (id: string): Promise<unknown> =>
    apiFetch(`/api/portal/client/users/${id}`, { method: HttpMethod.Delete })

  /**
   * Adds a sub-contact.
   *
   * @param contact - The contact's details, in the backend's `AddContactCommand` shape.
   * @returns The new contact's id.
   * @throws Whatever `apiFetch` throws.
   */
  const createContact = (contact: AccountContactInput): Promise<number> =>
    apiFetch('/api/portal/client/contacts', { method: HttpMethod.Post, body: contact })

  /**
   * Updates a sub-contact.
   *
   * @param id - The contact to update.
   * @param contact - The whole contact, in the backend's `UpdateContactCommand` shape (an update replaces it).
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const updateContact = (id: number, contact: AccountContactInput): Promise<unknown> =>
    apiFetch(`/api/portal/client/contacts/${id}`, { method: HttpMethod.Put, body: contact })

  /**
   * Removes a sub-contact.
   *
   * @param id - The contact to delete.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const removeContact = (id: number): Promise<unknown> =>
    apiFetch(`/api/portal/client/contacts/${id}`, { method: HttpMethod.Delete })

  /**
   * Reads the sub-contacts as a one-shot call.
   *
   * @returns Every sub-contact on the account.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchContacts = (): Promise<AccountContact[]> =>
    apiFetch<AccountContact[]>('/api/portal/client/contacts')

  /**
   * Reads the mail the system has sent this account.
   *
   * @returns The first page of up to 100 messages.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchEmails = (): Promise<PaginatedList<ClientEmailSummary>> =>
    apiFetch<PaginatedList<ClientEmailSummary>>('/api/portal/client/emails')

  /**
   * Reads one of the messages the system sent this account.
   *
   * @param id - Message id.
   * @returns The message.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchEmail = (id: string): Promise<ClientEmail> =>
    apiFetch<ClientEmail>(`/api/portal/client/emails/${id}`)

  /**
   * Reads one hosting service.
   *
   * @param id - Service id.
   * @returns The service.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchService = (id: string): Promise<ClientService> =>
    apiFetch<ClientService>(`/api/portal/client/services/${id}`)

  /**
   * Reads the nameservers and certificate of one hosting service.
   *
   * @param id - Service id.
   * @returns The hosting info.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchHostingInfo = (id: string): Promise<HostingInfo> =>
    apiFetch<HostingInfo>(`/api/portal/client/services/${id}/hosting-info`)

  /**
   * Reads whether a cancellation is pending on one hosting service.
   *
   * @param id - Service id.
   * @returns The cancellation status.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchCancellationStatus = (id: string): Promise<CancellationStatus> =>
    apiFetch<CancellationStatus>(`/api/portal/client/services/${id}/cancellation-status`)

  /**
   * Reads the invoices raised for one hosting service.
   *
   * @param id - Service id.
   * @returns The service's invoices.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchServiceInvoices = <T>(id: string): Promise<T> =>
    apiFetch<T>(`/api/portal/client/services/${id}/invoices`)

  /**
   * Changes the control-panel password on one hosting service.
   *
   * @param id - Service id.
   * @param password - The password to set.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const changeServicePassword = (id: string, password: string): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/change-password`, {
      method: HttpMethod.Post,
      body: { password }
    })

  /**
   * Reinstalls the hosting account of one service from its package. Destructive: the account's data is wiped.
   *
   * @param id - Service id.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const reinstallService = (id: string): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/reinstall`, { method: HttpMethod.Post })

  /**
   * Starts the signed-in client's free trial of a product.
   *
   * @param body - The product, and the location and SSH public key when the product asks for them.
   * @returns The id of the new service.
   * @throws Whatever `apiFetch` throws.
   */
  const startTrial = (body: TrialStartRequest): Promise<number> =>
    apiFetch<number>('/api/portal/client/services/trial', { method: HttpMethod.Post, body })

  /**
   * Ends the running free trial of a service and starts its paid billing now.
   *
   * @param id - Service id.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const upgradeTrial = (id: string): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/upgrade-trial`, { method: HttpMethod.Post })

  /**
   * Reads the SSH access summary of one hosting service.
   *
   * @param id - Service id.
   * @returns State, hostname, port and connect command, all resolved by the backend.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchSshAccess = (id: string): Promise<SshAccess> =>
    apiFetch<SshAccess>(`/api/portal/client/services/${id}/ssh`)

  /**
   * Lists the SSH keys of one hosting service.
   *
   * @param id - Service id.
   * @returns The keys, oldest first.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchSshKeys = (id: string): Promise<SshKey[]> =>
    apiFetch<SshKey[]>(`/api/portal/client/services/${id}/ssh/keys`)

  /**
   * Adds an ED25519 public key to one hosting service.
   *
   * @param id - Service id.
   * @param body - Label and public key line. Nothing else is accepted.
   * @returns The installed key.
   * @throws Whatever `apiFetch` throws.
   */
  const addSshKey = (id: string, body: { label: string, publicKey: string }): Promise<SshKey> =>
    apiFetch<SshKey>(`/api/portal/client/services/${id}/ssh/keys`, { method: HttpMethod.Post, body })

  /**
   * Revokes one SSH key of one hosting service.
   *
   * @param id - Service id.
   * @param keyId - The key's public id.
   * @returns Nothing useful; success is the absence of a throw.
   * @throws Whatever `apiFetch` throws.
   */
  const revokeSshKey = (id: string, keyId: string): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/ssh/keys/${encodeURIComponent(keyId)}`, { method: HttpMethod.Delete })

  /**
   * Requests cancellation of one hosting service.
   *
   * @param id - Service id.
   * @param body - Reason, and `type` as a backend `CancellationType` member name. Typed rather
   * than left open so a display string can never reach the endpoint again: the handler parses
   * this field with `Enum.Parse`, so prose such as "End of Billing Period" is rejected.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const cancelService = (
    id: string,
    body: { type: CancellationType; reason: string }
  ): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/cancel`, { method: HttpMethod.Post, body })

  /**
   * Withdraws the open end-of-billing-period cancellation request of one hosting service.
   *
   * @param id - Service id.
   * @returns Whatever the endpoint answers with (nothing on success).
   * @throws Whatever `apiFetch` throws; the API answers 404 when none is open and 409 when it is not an end-of-period one.
   */
  const withdrawCancellation = (id: string): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/cancellation`, { method: HttpMethod.Delete })

  /**
   * Lists the plans one hosting service can move to, each with its prorated amount.
   *
   * @param id - Service id.
   * @returns The plans; empty when there is nowhere to move.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchPlanChangeOptions = (id: string): Promise<ServicePlanChangeOption[]> =>
    apiFetch<ServicePlanChangeOption[]>(`/api/portal/client/services/${id}/plan-change-options`)

  /**
   * Names every location the service's product allows, whether it fixes one or lets the client choose, so the service screen
   * shows its location by name.
   *
   * @param id - Service id.
   * @returns The locations, in the product's order; empty when the product allows none.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchServiceLocations = (id: string): Promise<ProductLocation[]> =>
    apiFetch<ProductLocation[]>(`/api/portal/client/services/${id}/locations`)

  /**
   * Requests a move of one hosting service to another plan.
   *
   * @param id - Service id.
   * @param toProductId - The product of the plan to move to.
   * @returns Where the request stands: an invoice to pay, waiting for staff, or done.
   * @throws Whatever `apiFetch` throws.
   */
  const requestPlanChange = (id: string, toProductId: number): Promise<ServicePlanChangeResult> =>
    apiFetch<ServicePlanChangeResult>(`/api/portal/client/services/${id}/plan-change`, { method: HttpMethod.Post, body: { toProductId } })

  /**
   * Mints a single-sign-on URL into the service's control panel.
   *
   * @param id - Service id.
   * @returns The URL to open; it is short-lived, so it is fetched at click time rather than
   * rendered into the page.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const fetchPanelSsoUrl = (id: string): Promise<{ url: string }> =>
    apiFetch<{ url: string }>(`/api/portal/client/services/${id}/panel-sso`)

  /**
   * Reads how the client signs in by hand to the service's panel, for a panel that cannot issue a single sign on address.
   *
   * @param id - Service id.
   * @returns The panel's sign in page and the account's details; never a password.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchPanelLoginDetails = (id: string): Promise<PanelLoginDetails> =>
    apiFetch<PanelLoginDetails>(`/api/portal/client/services/${id}/panel-login`)

  /**
   * Address of the icon the plugin serving a service's panel ships, for an `<img>`: the portal's own route, which
   * asks the API for it with the caller's session. The plugin's version is part of the address, so an update is a new
   * address and the browser shows the new icon at once instead of the cached one.
   *
   * @param pluginId - Plugin id as its manifest declares it.
   * @param version - The plugin's version, as the API reports it next to the plugin.
   * @returns The same-origin address of the icon.
   */
  const panelPluginIconPath = (pluginId: string, version: string): string =>
    `/api/portal/client/plugins/${encodeURIComponent(pluginId)}/icon?v=${encodeURIComponent(version)}`

  /**
   * Completes first-time setup on a newly provisioned hosting service.
   *
   * @param id - Service id.
   * @param body - The setup answers.
   * @returns Whatever the endpoint answers with.
   * @throws Whatever `apiFetch` throws.
   */
  const setUpService = (id: string, body: Record<string, unknown>): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/setup`, { method: HttpMethod.Post, body })

  /**
   * Reads what the client may do with the service's virtual server.
   *
   * @param id - Service id.
   * @returns The capability flags; all false for a service that is not an active virtual server.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchServerCapabilities = (id: string): Promise<VirtualServerCapabilities> =>
    apiFetch<VirtualServerCapabilities>(`/api/portal/client/services/${id}/server/capabilities`)

  /**
   * Reads the live state and resource use of the service's virtual server.
   *
   * @param id - Service id.
   * @returns The reading; figures the provider does not report are null.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchServerUsage = (id: string): Promise<VirtualServerUsage> =>
    apiFetch<VirtualServerUsage>(`/api/portal/client/services/${id}/server/usage`)

  /**
   * Lists the images the service's virtual server can be rebuilt from.
   *
   * @param id - Service id.
   * @returns The images.
   * @throws Whatever `apiFetch` throws.
   */
  const fetchServerImages = (id: string): Promise<VirtualServerImage[]> =>
    apiFetch<VirtualServerImage[]>(`/api/portal/client/services/${id}/server/images`)

  /**
   * Powers the service's virtual server on or off, or restarts it.
   *
   * @param id - Service id.
   * @param action - Which power action to run.
   * @returns Nothing useful; success is the absence of a throw.
   * @throws Whatever `apiFetch` throws: the API's own refusal, which the caller shows as it is.
   */
  const runServerPowerAction = (
    id: string,
    action: ServerPowerAction
  ): Promise<unknown> =>
    apiFetch(`/api/portal/client/services/${id}/server/${action}`, { method: HttpMethod.Post })

  /**
   * Reinstalls the service's virtual server from an image. Wipes its disk.
   *
   * @param id - Service id.
   * @param imageId - The provider's id of the image, from {@link fetchServerImages}.
   * @returns The new root password, to be shown once.
   * @throws Whatever `apiFetch` throws.
   */
  const rebuildServer = (id: string, imageId: string): Promise<VirtualServerSecret> =>
    apiFetch<VirtualServerSecret>(`/api/portal/client/services/${id}/server/rebuild`, { method: HttpMethod.Post, body: { imageId } })

  /**
   * Issues a new root password for the service's virtual server.
   *
   * @param id - Service id.
   * @returns The new root password, to be shown once.
   * @throws Whatever `apiFetch` throws.
   */
  const resetServerRootPassword = (id: string): Promise<VirtualServerSecret> =>
    apiFetch<VirtualServerSecret>(`/api/portal/client/services/${id}/server/root-password`, { method: HttpMethod.Post })

  /**
   * Asks for a one-time web console address for the service's virtual server.
   *
   * @param id - Service id.
   * @returns The address and when it expires; it is opened at once, never rendered or kept.
   * @throws Whatever `apiFetch` throws.
   */
  const openServerConsole = (id: string): Promise<VirtualServerConsole> =>
    apiFetch<VirtualServerConsole>(`/api/portal/client/services/${id}/server/console`, { method: HttpMethod.Post })

  return {
    fetchMe,
    fetchSummary,
    fetchMeOnce,
    updateMe,
    fetchNotificationConsents,
    updateNotificationConsent,
    startEmailChange,
    confirmEmailChange,
    fetchServices,
    fetchInvoices,
    fetchDomains,
    fetchTickets,
    fetchUsers,
    inviteUser,
    removeUser,
    fetchInvitations,
    resendInvitation,
    cancelInvitation,
    fetchContacts,
    createContact,
    updateContact,
    removeContact,
    fetchEmails,
    fetchEmail,
    fetchService,
    fetchHostingInfo,
    fetchCancellationStatus,
    fetchServiceInvoices,
    changeServicePassword,
    reinstallService,
    startTrial,
    upgradeTrial,
    cancelService,
    withdrawCancellation,
    fetchPlanChangeOptions,
    fetchServiceLocations,
    requestPlanChange,
    fetchPanelSsoUrl,
    fetchPanelLoginDetails,
    panelPluginIconPath,
    setUpService,
    fetchSshAccess,
    fetchSshKeys,
    addSshKey,
    revokeSshKey,
    fetchServerCapabilities,
    fetchServerUsage,
    fetchServerImages,
    runServerPowerAction,
    rebuildServer,
    resetServerRootPassword,
    openServerConsole
  }
}
