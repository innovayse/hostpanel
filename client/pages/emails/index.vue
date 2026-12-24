<template>
  <ClientEmailsForwardNotice :icon="Mail" />
</template>

<script setup lang="ts">
/**
 * Email history entry point: the list lives in the account page's emails tab, so this route
 * only forwards there, showing the forwarding notice for the moment it takes.
 */
import { Mail } from 'lucide-vue-next'
import { clientAccountTabPath } from '~/constants/clientRoutes'
import { AccountTab } from '~/types/accounttab'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.account.tabEmails')

/** Builds a path in the active language. */
const localePath = useLocalePath()

await navigateTo(localePath(clientAccountTabPath(AccountTab.Emails)), { replace: true })
</script>
