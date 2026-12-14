<template>
  <ClientEmailsForwardNotice :icon="UserRound" />
</template>

<script setup lang="ts">
/**
 * Profile entry point: the details live in the account page's details tab, so this route only
 * forwards there, showing the forwarding notice for the moment it takes.
 */
import { UserRound } from 'lucide-vue-next'
import { clientAccountTabPath } from '~/constants/clientRoutes'
import { AccountTab } from '~/types/accounttab'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** Builds a path in the active language. */
const localePath = useLocalePath()

await navigateTo(localePath(clientAccountTabPath(AccountTab.Details)), { replace: true })
</script>
