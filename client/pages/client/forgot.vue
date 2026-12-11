<template>
  <ClientForgotPasswordPanel />
</template>

<script setup lang="ts">
/**
 * Legacy address `/client/forgot`: forwards (replacing the history entry, with a 301 on the server) to
 * `/client/forgot-password`, the one reset-request page the sign-in page links to. Keeping a single page means the
 * SSO forwarding there applies to every way in, and old links and bookmarks still land on the form. The panel is
 * rendered only for the instant before a client-side redirect lands, so the visitor never sees an empty page.
 */
import { CLIENT_FORGOT_PASSWORD_PATH } from '~/constants/clientRoutes'

definePageMeta({ layout: false })

/** Builds a path in the active language. */
const localePath = useLocalePath()
/** The current route; its query (an email to prefill, a return address) is carried over. */
const route = useRoute()

await navigateTo({ path: localePath(CLIENT_FORGOT_PASSWORD_PATH), query: route.query }, { replace: true, redirectCode: 301 })
</script>
