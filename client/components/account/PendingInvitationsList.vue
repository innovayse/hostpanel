<template>
  <UiCard :title="$t('client.users.pendingInvitations')" data-testid="account-invitation-list">
    <UiStack gap="md">
      <UiAlert v-if="invitationError" :variant="UiAlertVariant.Error" data-testid="account-invitation-error">
        {{ invitationError }}
      </UiAlert>
      <UiAlert v-if="resentTo" :variant="UiAlertVariant.Success" data-testid="account-invitation-resent">
        {{ $t('client.users.invitationResent', { email: resentTo }) }}
      </UiAlert>

      <UiTable
        v-if="invitations.length"
        flush
        scrollable
        :label="$t('client.users.pendingInvitations')"
        :columns="4"
        :loading="loading"
      >
        <template #head>
          <UiTableHead>
            <UiTableRow :hoverable="false">
              <UiTableTh>{{ $t('client.users.emailLabel') }}</UiTableTh>
              <UiTableTh>{{ $t('client.users.permissions') }}</UiTableTh>
              <UiTableTh>{{ $t('client.users.colExpires') }}</UiTableTh>
              <UiTableTh actions />
            </UiTableRow>
          </UiTableHead>
        </template>
        <UiTableBody>
          <UiTableRow v-for="invitation in invitations" :key="invitation.id" :data-testid="`account-invitation-${invitation.id}`">
            <UiTableTd>
              <UiText :as="UiTextTag.Span" size="sm" weight="medium">{{ invitation.email }}</UiText>
            </UiTableTd>
            <UiTableTd>
              <UiText :as="UiTextTag.Span" size="sm" tone="subtle">{{ permissionSummary(invitation.permissions) }}</UiText>
            </UiTableTd>
            <UiTableTd>
              <UiStack direction="row" align="center" gap="sm">
                <UiText :as="UiTextTag.Span" size="sm" tone="subtle">{{ formatDateTime(invitation.expiresAt) }}</UiText>
                <UiBadge v-if="invitation.isExpired" :variant="UiTone.Warning" size="sm" rounded>
                  {{ $t('client.users.expired') }}
                </UiBadge>
              </UiStack>
            </UiTableTd>
            <UiTableTd align="right">
              <UiRowActions :actions="rowActions(invitation)" :testid="`account-invitation-actions-${invitation.id}`" />
            </UiTableTd>
          </UiTableRow>
        </UiTableBody>
      </UiTable>
    </UiStack>

    <UiConfirmDialog
      :open="pendingCancel !== null"
      :title="$t('client.users.cancelInviteConfirm', { email: pendingCancel?.email ?? '' })"
      :description="$t('client.users.cancelInviteConfirmDesc')"
      :confirm-label="$t('client.users.cancelInvite')"
      :loading="busyInvitationId !== null"
      variant="danger"
      @confirm="onConfirmCancel"
      @cancel="pendingCancel = null"
    />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PendingInvitationsList: the invitations nobody has accepted yet (address, permissions, expiry), each with "resend"
 * and a confirmed "cancel".
 *
 * A refusal stays in the account store, worded by the API, and is shown above the table.
 *
 * @module components/account/PendingInvitationsList
 */

import { Ban, Send } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import { useAccountStore } from '~/stores/account'
import { ActionOutcome } from '~/types/actionoutcome'
import type { PendingInvitation } from '~/types/pendinginvitation'
import { Permission } from '~/types/permission'
import type { UiRowAction } from '~/types/uirowaction'
import { formatDateTime } from '~/utils/formatDate'
import { UiAlertVariant, UiTextTag, UiTone } from '~/utils/ui/enums'

/** Props of {@link PendingInvitationsList}. */
interface Props {
  /** The invitations to list. */
  invitations: PendingInvitation[]
  /** Whether the list is still being read. */
  loading: boolean
}

defineProps<Props>()

/** Events of {@link PendingInvitationsList}. */
const emit = defineEmits<{
  /** An invitation was resent or cancelled, so the list should be read again. */
  changed: []
}>()

/** Translator for the permission names and the action labels. */
const { t } = useI18n()

/** The account store that resends and cancels. */
const account = useAccountStore()

/** Progress and the API's refusal sentence. */
const { busyInvitationId, invitationError } = storeToRefs(account)

/** The invitation the confirmation dialog is about, or null when it is closed. */
const pendingCancel = ref<PendingInvitation | null>(null)

/** The address the last resend went to; empty otherwise. */
const resentTo = ref('')

/** The label key of each single permission. */
const PERMISSION_KEYS: ReadonlyArray<readonly [Permission, string]> = [
  [Permission.ModifyMasterProfile, 'client.users.permProfile'],
  [Permission.ViewManageContacts, 'client.users.permContacts'],
  [Permission.ViewProductsServices, 'client.users.permProducts'],
  [Permission.ViewModifyPasswords, 'client.users.permPasswords'],
  [Permission.AllowSingleSignOn, 'client.users.permSso'],
  [Permission.ViewDomains, 'client.users.permDomains'],
  [Permission.ManageDomainSettings, 'client.users.permDomainMgmt'],
  [Permission.ViewPayInvoices, 'client.users.permInvoices'],
  [Permission.ViewAcceptQuotes, 'client.users.permQuotes'],
  [Permission.ViewOpenSupportTickets, 'client.users.permTickets'],
  [Permission.ViewManageAffiliate, 'client.users.permAffiliate'],
  [Permission.ViewEmails, 'client.users.permEmails'],
  [Permission.PlaceNewOrders, 'client.users.permOrders']
]

/**
 * Names the permissions an invitation grants.
 *
 * @param permissions - The bit-flags value.
 * @returns "All permissions", or the granted names separated by commas.
 */
const permissionSummary = (permissions: number): string => {
  if ((permissions & Permission.All) === Permission.All) {
    return t('client.users.permAll')
  }
  return PERMISSION_KEYS.filter(([flag]) => (permissions & flag) !== 0)
    .map(([, key]) => t(key))
    .join(', ')
}

/**
 * Mails the invitation again and asks for a fresh list when it worked.
 *
 * @param invitation - The invitation to resend.
 * @returns Nothing.
 */
const onResend = async (invitation: PendingInvitation): Promise<void> => {
  resentTo.value = ''
  if (busyInvitationId.value !== null) {
    return
  }
  if (await account.resendInvitation(invitation.id) === ActionOutcome.Succeeded) {
    resentTo.value = invitation.email
    emit('changed')
  }
}

/**
 * The actions of one invitation row.
 *
 * @param invitation - The invitation the row shows.
 * @returns Resend and cancel.
 */
const rowActions = (invitation: PendingInvitation): UiRowAction[] => [
  { key: 'resend', label: t('client.users.resendInvite'), icon: Send, onSelect: () => onResend(invitation) },
  { key: 'cancel', label: t('client.users.cancelInvite'), icon: Ban, onSelect: () => { pendingCancel.value = invitation } }
]

/** Withdraws the confirmed invitation and asks for a fresh list when it worked. */
const onConfirmCancel = async (): Promise<void> => {
  const invitation = pendingCancel.value
  if (invitation === null) {
    return
  }
  resentTo.value = ''
  // A refusal lands in the store, worded by the API; the dialog closes either way.
  if (await account.cancelInvitation(invitation.id) === ActionOutcome.Succeeded) {
    emit('changed')
  }
  pendingCancel.value = null
}
</script>
