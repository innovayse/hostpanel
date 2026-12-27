<template>
  <UiStack gap="xl" data-testid="account-team-tab">
    <AccountTeamMembersList :users="users" :loading="usersLoading" @changed="account.loadUsers()" />
    <AccountPendingInvitationsList
      v-if="invitations.length || invitationError"
      :invitations="invitations"
      :loading="invitationsLoading"
      @changed="account.loadInvitations()"
    />
    <AccountInviteUserForm @invited="onInvited" />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * TeamTab. The "User Management" tab: who has access, who is invited, and the form to invite someone.
 *
 * Each part asks this tab for a fresh list after it changes one; the lists themselves live in the
 * account store.
 *
 * @module components/account/TeamTab
 */

import { storeToRefs } from 'pinia'
import { useAccountStore } from '~/stores/account'

/** The account store that holds the team list. */
const account = useAccountStore()

/** The team members, the pending invitations and their read state. */
const { users, usersLoading, invitations, invitationsLoading, invitationError } = storeToRefs(account)

/** Reads both lists again after an invitation went out. */
const onInvited = async (): Promise<void> => {
  await Promise.all([account.loadUsers(), account.loadInvitations()])
}
</script>
