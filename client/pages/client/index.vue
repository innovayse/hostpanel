<template>
  <!-- Never shown: the page only forwards to the dashboard. -->
  <span hidden />
</template>

<script setup lang="ts">
/**
 * The client area's own address (`/client`, and its language twins).
 *
 * The sign-on provider and old bookmarks send people to the bare area address; it answered 404.
 * It is the dashboard's entry: `client-auth` first sends a visitor with no session to sign in, and a
 * signed-in one is forwarded to the dashboard in the language they came in.
 */
import { CLIENT_DASHBOARD_PATH } from '~/constants/clientRoutes'

definePageMeta({ middleware: 'client-auth' })

/** Builds a path in the active language. */
const localePath = useLocalePath()

await navigateTo(localePath(CLIENT_DASHBOARD_PATH), { replace: true })
</script>
