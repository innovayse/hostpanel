<script setup lang="ts">
/**
 * The invitations to a client that nobody has accepted yet (address, permissions, expiry), each with "resend" and a
 * confirmed "cancel". It draws nothing while there are none. The page calls `reload` after it sends an invitation; a
 * refused resend or cancel is shown by the page from the client-users store.
 */
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiRowActions from '@/components/ui/UiRowActions.vue'
import UiSchemaTableHead from '@/components/ui/UiSchemaTableHead.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import { formatDateTime } from '@/lib/format'
import { Icon } from '@/lib/icons'
import { useClientUsersStore } from '@/stores/clientUsers'
import type { ClientInvitationItem } from '@/types/clientinvitation'
import { ClientPermission, PERMISSION_LABELS } from '@/types/clientuser'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import type { UiMenuAction } from '@/utils/ui/menu'
import type { SkeletonColumn } from '@/utils/ui/skeletonSchema'
import { UiTableDensity } from '@/utils/ui/injection'
import { UiColumnKind, UiColumnSize } from '@/utils/ui/table'
import { UiHeadingVariant } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** Props of the component. */
const props = defineProps<{
  /** The client whose invitations are listed. */
  clientId: string
}>()

/** Events of the component. */
const emit = defineEmits<{
  /** A resend or cancel succeeded; carries the sentence to show. */
  notice: [message: string]
}>()

const { t } = useI18n()

/** Client users store, the only caller of the invitation endpoints. */
const store = useClientUsersStore()

/** Columns of the table. */
const columns: readonly SkeletonColumn[] = [
  { key: 'email', label: 'shared.email', size: UiColumnSize.Grow },
  { key: 'permissions', label: 'clients.clientUsers.permissions' },
  { key: 'expires', label: 'clients.clientUsers.invitationExpires', kind: UiColumnKind.Date },
  { key: 'actions', actions: true },
]

/** The pending invitations. */
const invitations = ref<ClientInvitationItem[]>([])

/** The invitation awaiting cancel confirmation, null when nothing is staged. */
const cancelTarget = ref<ClientInvitationItem | null>(null)

/** True while a resend or cancel is in flight. */
const busy = ref(false)

/**
 * Reads the pending invitations again.
 *
 * @returns Promise that resolves when the list is read.
 */
const reload = async (): Promise<void> => {
  invitations.value = await store.fetchInvitations(props.clientId) ?? []
}

/**
 * Names the permissions an invitation grants.
 *
 * @param permissions - The bit-flags value.
 * @returns "All permissions", or the granted names separated by commas.
 */
const permissionSummary = (permissions: number): string => {
  if ((permissions & ClientPermission.All) === ClientPermission.All) {
    return t('clients.clientUsers.allPermissions')
  }
  return PERMISSION_LABELS.filter((p) => (permissions & p.flag) !== 0).map((p) => p.label).join(', ')
}

/**
 * Mails the invitation again and reads the list again when it worked.
 *
 * @param invitation - The invitation to resend.
 * @returns Promise that resolves when the attempt has finished.
 */
const resend = async (invitation: ClientInvitationItem): Promise<void> => {
  if (busy.value) {
    return
  }
  busy.value = true
  const sent = await store.resendInvitation(props.clientId, invitation.id)
  busy.value = false
  if (sent) {
    emit('notice', t('clients.clientUsers.invitationSentTo', { email: invitation.email }))
    await reload()
  }
}

/**
 * Withdraws the staged invitation and clears the prompt.
 *
 * @returns Promise that resolves when the attempt has finished.
 */
const confirmCancel = async (): Promise<void> => {
  const target = cancelTarget.value
  if (!target) {
    return
  }
  busy.value = true
  const cancelled = await store.cancelInvitation(props.clientId, target.id)
  busy.value = false
  cancelTarget.value = null
  if (cancelled) {
    emit('notice', t('clients.clientUsers.invitationCancelled'))
    await reload()
  }
}

/**
 * Row actions for a pending invitation.
 *
 * @param invitation - The invitation whose actions to build.
 * @returns The action list passed to UiRowActions.
 */
const invitationActions = (invitation: ClientInvitationItem): UiMenuAction[] => [
  {
    label: t('clients.clientUsers.resendInvitation'),
    icon: Icon.Send,
    testid: `client-invitations-resend-${invitation.id}`,
    /** Mails the invitation again. */
    onSelect: () => { void resend(invitation) },
  },
  {
    label: t('clients.clientUsers.cancelInvitation'),
    icon: Icon.Trash,
    testid: `client-invitations-cancel-${invitation.id}`,
    /** Asks before the invitation is withdrawn. */
    onSelect: () => { cancelTarget.value = invitation },
    danger: true,
  },
]

onMounted(() => reload())

defineExpose({ reload })
</script>

<template>
  <UiStack v-if="invitations.length > 0 || store.invitationsError">
    <UiHeading :level="2" :variant="UiHeadingVariant.Section">{{ t('clients.clientUsers.pendingInvitations') }}</UiHeading>
    <UiAlert v-if="store.invitationsError" :variant="UiTone.Danger" data-testid="client-invitations-error">
      {{ store.invitationsError }}
    </UiAlert>

    <UiDataTable v-if="invitations.length > 0" :density="UiTableDensity.Comfortable" data-testid="client-invitations-table">
      <UiSchemaTableHead :columns="columns" />
      <UiTableBody>
        <UiTableRow v-for="invitation in invitations" :key="invitation.id" hoverable>
          <UiTableCell>{{ invitation.email }}</UiTableCell>
          <UiTableCell muted>{{ permissionSummary(invitation.permissions) }}</UiTableCell>
          <UiTableCell muted>
            <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :gap="UiGap.Sm">
              {{ formatDateTime(invitation.expiresAt) }}
              <UiBadge v-if="invitation.isExpired" :tone="UiTone.Warning" small>{{ t('clients.clientUsers.invitationExpired') }}</UiBadge>
            </UiStack>
          </UiTableCell>
          <UiTableCell actions>
            <UiRowActions :actions="invitationActions(invitation)" :testid="`client-invitations-actions-${invitation.id}`" />
          </UiTableCell>
        </UiTableRow>
      </UiTableBody>
    </UiDataTable>

    <UiDialog
      v-if="cancelTarget"
      :variant="UiDialogVariant.Confirm"
      :title="t('clients.clientUsers.cancelInvitation')"
      :message="t('clients.clientUsers.confirmCancelInvitation', { email: cancelTarget.email })"
      :confirm-label="t('clients.clientUsers.cancelInvitation')"
      :loading="busy"
      :tone="UiTone.Danger"
      @confirm="confirmCancel"
      @close="cancelTarget = null"
    />
  </UiStack>
</template>
