/**
 * Pinia store for the changes made on the client account page: profile, sign-in address, team
 * members, contacts, two-factor and the default gateway.
 *
 * The page renders this state and branches on the returned outcomes; no API call and no
 * `try/catch` lives in the view. Every refusal is kept as the API's own sentence, read through
 * `lib/errorHandler.ts`. URLs and transport belong to {@link useClientApi}, {@link useBillingApi}
 * and {@link useAuthApi}.
 *
 * @module stores/account
 */

import { defineStore } from 'pinia'
import QRCode from 'qrcode'
import { useAuthApi } from '~/composables/apis/useAuthApi'
import { useBillingApi } from '~/composables/apis/useBillingApi'
import { useClientApi } from '~/composables/apis/useClientApi'
import { Permission } from '~/types/permission'
import { useAuthStore } from '~/stores/auth'
import { useClientStore } from '~/stores/client'
import { ActionOutcome } from '~/types/actionoutcome'
import { ContactSaveOutcome } from '~/types/contactsaveoutcome'
import type { AccountContact } from '~/types/accountcontact'
import type { AccountContactInput } from '~/types/accountcontactinput'
import type { ClientEmailSummary } from '~/types/clientemailsummary'
import type { EmailChangeInput } from '~/types/emailchangeinput'
import { EmailConfirmationStatus } from '~/types/emailconfirmationstatus'
import type { GatewayMethod } from '~/types/gatewaymethod'
import type { ProfileUpdate } from '~/types/profileupdate'
import type { TeamMember } from '~/types/teammember'
import type { InviteUserPayload } from '~/types/inviteuserpayload'
import type { PendingInvitation } from '~/types/pendinginvitation'
import type { NotificationAddressKind } from '~/types/notificationaddresskind'
import type { NotificationConsent } from '~/types/notificationconsent'
import { TwoFactorMode } from '~/types/twofactormode'
import type { TwoFactorSetup } from '~/types/twofactorsetup'
import { apiErrorMessage, apiFieldErrors } from '~/lib/errorHandler'
import { translate } from '~/utils/translate'

/**
 * Store behind `pages/account/index.vue`.
 *
 * @returns The loading/error state per section and the actions that change the account.
 */
export const useAccountStore = defineStore('account', () => {
  const clientApi = useClientApi()
  const billingApi = useBillingApi()
  const authApi = useAuthApi()

  /**
   * Field-level messages of the last refused form post (profile, contact), keyed by camelCase field name (`UiField` renders
   * `fieldErrors[name]`); empty when the refusal was not about fields or nothing was refused.
   */
  const fieldErrors = ref<Record<string, string>>({})

  // ── Reads ──────────────────────────────────────────────────────────────────
  // Each list below is an optional part of the page: a failed read leaves it empty and its
  // error sentence set, so a tab can say "we could not ask" instead of "you have none".

  /** The team members with access to the account. */
  const users = ref<TeamMember[]>([])
  /** Whether the team list is being read. */
  const usersLoading = ref(false)

  /** The account's sub-contacts. */
  const contacts = ref<AccountContact[]>([])
  /** Whether the contact list is being read. */
  const contactsLoading = ref(false)

  /** The mail the system has sent the account. */
  const emails = ref<ClientEmailSummary[]>([])
  /** Whether the sent-mail list is being read. */
  const emailsLoading = ref(false)

  /** The gateways the profile can name as its default payment method. */
  const gatewayMethods = ref<GatewayMethod[]>([])

  /**
   * Whether a customer-only list may be asked for: the identity is a customer account (the same gate every customer-only
   * section waits on) and the person holds the permission the list needs. Anyone else would only be refused.
   *
   * @param permission - The permission the list needs.
   * @returns True when the read may be sent.
   */
  const mayRead = async (permission: Permission): Promise<boolean> => {
    const client = useClientStore()
    return (await client.isCustomerAccount()) && client.mayDo(permission)
  }

  /**
   * Reads the team members.
   *
   * @returns Nothing; a failure, or a person without the permission, leaves the list empty.
   */
  const loadUsers = async (): Promise<void> => {
    // The team list is for a person with full access.
    if (!(await mayRead(Permission.All))) {
      users.value = []
      return
    }
    usersLoading.value = true
    try {
      users.value = await clientApi.fetchUsers()
    } catch {
      users.value = []
    } finally {
      usersLoading.value = false
    }
  }

  /**
   * Reads the sub-contacts.
   *
   * @returns Nothing; a failure leaves the list empty.
   */
  const loadContacts = async (): Promise<void> => {
    if (!(await mayRead(Permission.ViewManageContacts))) {
      contacts.value = []
      return
    }
    contactsLoading.value = true
    try {
      contacts.value = await clientApi.fetchContacts()
    } catch {
      contacts.value = []
    } finally {
      contactsLoading.value = false
    }
  }

  /**
   * Reads the sent-mail list.
   *
   * @returns Nothing; a failure leaves the list empty.
   */
  const loadEmails = async (): Promise<void> => {
    if (!(await mayRead(Permission.ViewEmails))) {
      emails.value = []
      return
    }
    emailsLoading.value = true
    try {
      emails.value = (await clientApi.fetchEmails()).items
    } catch {
      emails.value = []
    } finally {
      emailsLoading.value = false
    }
  }

  /**
   * Reads the gateways the profile can name as its default; a failure leaves the list empty.
   *
   * @returns Nothing.
   */
  const loadGatewayMethods = async (): Promise<void> => {
    try {
      gatewayMethods.value = await billingApi.fetchGatewayMethods()
    } catch {
      gatewayMethods.value = []
    }
  }

  // ── Profile ────────────────────────────────────────────────────────────────

  /** Whether the profile save is in flight. */
  const saving = ref(false)

  /** The API's sentence for the last refused profile save; empty when there is none. */
  const saveError = ref('')

  /**
   * Saves the profile and reloads it so the client store agrees with the server.
   *
   * @param profile - The members to change, under the backend's names.
   * @returns How the save ended; on `Failed`, {@link saveError} holds the sentence.
   */
  const saveProfile = async (profile: ProfileUpdate): Promise<ActionOutcome> => {
    saving.value = true
    saveError.value = ''
    fieldErrors.value = {}
    try {
      await clientApi.updateMe(profile)
      await useClientStore().fetchUser(true)
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      saveError.value = apiErrorMessage(e)
      fieldErrors.value = apiFieldErrors(e)
      return ActionOutcome.Failed
    } finally {
      saving.value = false
    }
  }

  // ── Notification consents ──────────────────────────────────────────────────

  /** Every notification consent the backend reported, offered or not. */
  const consents = ref<NotificationConsent[]>([])

  /** The API's sentence for the last refused consent change; empty when there is none. */
  const consentError = ref('')

  /**
   * Reads the notification consents. A failed read leaves the list empty, so the block stays hidden and the profile usable.
   *
   * @returns Nothing.
   */
  const loadConsents = async (): Promise<void> => {
    try {
      consents.value = await clientApi.fetchNotificationConsents()
    } catch {
      consents.value = []
    }
  }

  /**
   * Gives or withdraws one consent and keeps the list the backend answers with.
   *
   * @param addressKind - The kind of address whose consent changes.
   * @param granted - The state the reader asked for.
   * @returns How the change ended; on `Failed`, {@link consentError} holds the sentence.
   */
  const setConsent = async (addressKind: NotificationAddressKind, granted: boolean): Promise<ActionOutcome> => {
    consentError.value = ''
    try {
      consents.value = await clientApi.updateNotificationConsent({ addressKind, granted })
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      consentError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    }
  }

  // ── Sign-in address ───────────────────────────────────────────────────────

  /** Whether an address change is being asked for. */
  const emailChangeSaving = ref(false)

  /** The API's sentence for the last refused address change; empty when there is none. */
  const emailChangeError = ref('')

  /** The new address the last confirmation link went to; null until one was sent. */
  const emailChangeSentTo = ref<string | null>(null)

  /** Where the confirmation of an address change stands, for the page the link opens. */
  const emailChangeConfirmStatus = ref<EmailConfirmationStatus>(EmailConfirmationStatus.Pending)

  /** The sentence for a refused confirmation; empty when there is none. */
  const emailChangeConfirmError = ref('')

  /**
   * Asks to move the sign-in to a new address. Nothing changes until the link mailed to the new
   * address is followed; until then {@link emailChangeSentTo} says where it went.
   *
   * @param input - The new address and the current password.
   * @returns How it ended; on `Failed`, {@link emailChangeError} and {@link fieldErrors} hold the reasons.
   */
  const startEmailChange = async (input: EmailChangeInput): Promise<ActionOutcome> => {
    emailChangeSaving.value = true
    emailChangeError.value = ''
    fieldErrors.value = {}
    try {
      await clientApi.startEmailChange(input)
      emailChangeSentTo.value = input.newEmail
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      emailChangeError.value = apiErrorMessage(e)
      fieldErrors.value = apiFieldErrors(e)
      return ActionOutcome.Failed
    } finally {
      emailChangeSaving.value = false
    }
  }

  /**
   * Makes an address change effective from the link's address and token. The server ends every
   * session of the account with it, so this browser's session is ended too and the person signs
   * in again with the new address.
   *
   * @param email - The new address from the link, empty when missing.
   * @param token - The token from the link, empty when missing.
   * @returns The resulting status; on `Failed`, {@link emailChangeConfirmError} holds the sentence.
   */
  const confirmEmailChange = async (email: string, token: string): Promise<EmailConfirmationStatus> => {
    emailChangeConfirmStatus.value = EmailConfirmationStatus.Pending
    emailChangeConfirmError.value = ''
    if (!email || !token) {
      emailChangeConfirmError.value = translate('client.confirmEmail.invalidLink')
      emailChangeConfirmStatus.value = EmailConfirmationStatus.Failed
      return emailChangeConfirmStatus.value
    }
    try {
      await clientApi.confirmEmailChange(email, token)
      emailChangeSentTo.value = null
      await useAuthStore().endLocalSession()
      emailChangeConfirmStatus.value = EmailConfirmationStatus.Confirmed
    } catch (e: unknown) {
      emailChangeConfirmError.value = apiErrorMessage(e)
      emailChangeConfirmStatus.value = EmailConfirmationStatus.Failed
    }
    return emailChangeConfirmStatus.value
  }

  // ── Team members ───────────────────────────────────────────────────────────

  /** Whether an invitation is being sent. */
  const inviting = ref(false)

  /** The API's sentence for the last refused invite or removal; empty when there is none. */
  const inviteError = ref('')

  /** Id of the team member being removed, or null. */
  const removingUserId = ref<string | null>(null)

  /**
   * Sends a team invitation.
   *
   * @param invite - Email, names and permissions of the invitee.
   * @returns How it ended; on `Failed`, {@link inviteError} holds the sentence.
   */
  const inviteUser = async (invite: InviteUserPayload): Promise<ActionOutcome> => {
    inviting.value = true
    inviteError.value = ''
    try {
      await clientApi.inviteUser(invite)
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      inviteError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      inviting.value = false
    }
  }

  /**
   * Removes a team member's access.
   *
   * @param id - Id of the member.
   * @returns How it ended; on `Failed`, {@link inviteError} holds the sentence.
   */
  const removeUser = async (id: string): Promise<ActionOutcome> => {
    removingUserId.value = id
    inviteError.value = ''
    try {
      await clientApi.removeUser(id)
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      inviteError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      removingUserId.value = null
    }
  }

  // ── Pending invitations ────────────────────────────────────────────────────

  /** The invitations nobody has accepted yet. */
  const invitations = ref<PendingInvitation[]>([])

  /** Whether the invitation list is being read. */
  const invitationsLoading = ref(false)

  /** The API's sentence for the last failed invitation read, resend or cancel; empty when there is none. */
  const invitationError = ref('')

  /** Id of the invitation being resent or cancelled, or null. */
  const busyInvitationId = ref<number | null>(null)

  /**
   * Reads the pending invitations.
   *
   * @returns Nothing; a failure leaves the list empty and {@link invitationError} set, a person without the
   * permission leaves both empty.
   */
  const loadInvitations = async (): Promise<void> => {
    invitationError.value = ''
    if (!(await mayRead(Permission.All))) {
      invitations.value = []
      return
    }
    invitationsLoading.value = true
    try {
      invitations.value = await clientApi.fetchInvitations()
    } catch (e: unknown) {
      invitations.value = []
      invitationError.value = apiErrorMessage(e)
    } finally {
      invitationsLoading.value = false
    }
  }

  /**
   * Runs one change to an invitation.
   *
   * @param id - The invitation being changed.
   * @param change - The request to run.
   * @returns How it ended; on `Failed`, {@link invitationError} holds the sentence and the list was read again.
   */
  const changeInvitation = async (id: number, change: (invitationId: number) => Promise<unknown>): Promise<ActionOutcome> => {
    busyInvitationId.value = id
    invitationError.value = ''
    try {
      await change(id)
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      invitationError.value = apiErrorMessage(e)
      // A refusal often means the invitation is gone (accepted, or cancelled elsewhere): the list is read again, beside the sentence.
      invitations.value = await clientApi.fetchInvitations().catch(() => invitations.value)
      return ActionOutcome.Failed
    } finally {
      busyInvitationId.value = null
    }
  }

  /**
   * Mails an invitation again with a new link.
   *
   * @param id - The invitation.
   * @returns How it ended.
   */
  const resendInvitation = (id: number): Promise<ActionOutcome> => changeInvitation(id, clientApi.resendInvitation)

  /**
   * Withdraws an invitation.
   *
   * @param id - The invitation.
   * @returns How it ended.
   */
  const cancelInvitation = (id: number): Promise<ActionOutcome> => changeInvitation(id, clientApi.cancelInvitation)

  // ── Contacts ───────────────────────────────────────────────────────────────

  /** Whether a contact save is in flight. */
  const contactSaving = ref(false)

  /** The API's sentence for the last refused contact save; empty when there is none. */
  const contactError = ref('')

  /**
   * Creates a contact, or updates one when an id is given.
   *
   * @param id - Contact id, or null to create.
   * @param body - The contact, in the backend's request shape.
   * @returns `Invalid` when a name is missing (no request made), otherwise how the call ended.
   */
  const saveContact = async (id: number | null, body: AccountContactInput): Promise<ContactSaveOutcome> => {
    contactError.value = ''
    fieldErrors.value = {}
    if (!body.firstName || !body.lastName) {
      return ContactSaveOutcome.Invalid
    }
    contactSaving.value = true
    try {
      if (id === null) {
        await clientApi.createContact(body)
      } else {
        await clientApi.updateContact(id, body)
      }
      return ContactSaveOutcome.Saved
    } catch (e: unknown) {
      contactError.value = apiErrorMessage(e)
      fieldErrors.value = apiFieldErrors(e)
      return ContactSaveOutcome.Failed
    } finally {
      contactSaving.value = false
    }
  }

  /**
   * Deletes a contact.
   *
   * @param id - Contact id.
   * @returns How it ended; a failure is not surfaced beyond the outcome.
   */
  const removeContact = async (id: number): Promise<ActionOutcome> => {
    try {
      await clientApi.removeContact(id)
      return ActionOutcome.Succeeded
    } catch {
      return ActionOutcome.Failed
    }
  }

  // ── Two-factor ─────────────────────────────────────────────────────────────

  /** Whether enrolment is being started. */
  const tfaLoading = ref(false)

  /** The sentence for a failed enrolment start; null when there is none. */
  const tfaError = ref<string | null>(null)

  /** Whether the dialog's code is being submitted. */
  const tfaSaving = ref(false)

  /** The sentence for a refused code; empty when there is none. */
  const tfaModalError = ref('')

  /**
   * Starts two-factor enrolment and renders the QR code locally.
   *
   * @returns The secret, URI and QR data URL, or null on failure ({@link tfaError} then holds
   * the sentence).
   */
  const startTwoFactorSetup = async (): Promise<TwoFactorSetup | null> => {
    tfaLoading.value = true
    tfaError.value = null
    try {
      const data = await authApi.setupTwoFactor()
      const qrDataUrl = await QRCode.toDataURL(data.qrCodeUri, { width: 180, margin: 2 })
      return { secret: data.secret, qrCodeUri: data.qrCodeUri, qrDataUrl }
    } catch (e: unknown) {
      tfaError.value = apiErrorMessage(e)
      return null
    } finally {
      tfaLoading.value = false
    }
  }

  /**
   * Submits the dialog's code for the given direction. Switching on refreshes the profile;
   * switching off ends every session of the account on the server, so this browser is signed
   * out and sent to sign in again.
   *
   * @param mode - Whether to switch two-factor on or off.
   * @param code - The authenticator code.
   * @param currentPassword - The account's current password; required to switch it off, unused to switch it on.
   * @returns How it ended; on `Failed`, {@link tfaModalError} holds the sentence.
   */
  const submitTwoFactor = async (mode: TwoFactorMode, code: string, currentPassword = ''): Promise<ActionOutcome> => {
    tfaSaving.value = true
    tfaModalError.value = ''
    try {
      if (mode === TwoFactorMode.Enable) {
        await authApi.enableTwoFactor(code)
        // The flag lives on the profile, so refresh it rather than leaving the store disagreeing.
        await useClientStore().fetchUser(true)
      } else {
        await authApi.disableTwoFactor(code, currentPassword)
        await useAuthStore().signOut()
      }
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      tfaModalError.value = apiErrorMessage(e)
      return ActionOutcome.Failed
    } finally {
      tfaSaving.value = false
    }
  }

  /**
   * Clears every modal-level error, called when a modal is (re)opened so a stale sentence
   * from the previous attempt is not shown.
   *
   * @returns Nothing.
   */
  const clearModalErrors = (): void => {
    saveError.value = ''
    emailChangeError.value = ''
    contactError.value = ''
    tfaModalError.value = ''
    fieldErrors.value = {}
  }

  return {
    users,
    usersLoading,
    loadUsers,
    contacts,
    contactsLoading,
    loadContacts,
    emails,
    emailsLoading,
    loadEmails,
    gatewayMethods,
    loadGatewayMethods,
    fieldErrors,
    saving,
    saveError,
    saveProfile,
    consents,
    consentError,
    loadConsents,
    setConsent,
    emailChangeSaving,
    emailChangeError,
    emailChangeSentTo,
    emailChangeConfirmStatus,
    emailChangeConfirmError,
    startEmailChange,
    confirmEmailChange,
    inviting,
    inviteError,
    removingUserId,
    inviteUser,
    removeUser,
    invitations,
    invitationsLoading,
    invitationError,
    busyInvitationId,
    loadInvitations,
    resendInvitation,
    cancelInvitation,
    contactSaving,
    contactError,
    saveContact,
    removeContact,
    tfaLoading,
    tfaError,
    tfaSaving,
    tfaModalError,
    startTwoFactorSetup,
    submitTwoFactor,
    clearModalErrors
  }
})
