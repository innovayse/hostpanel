<template>
  <ClientOrderFrame>
    <HostingPage />
  </ClientOrderFrame>
</template>

<script setup lang="ts">
/**
 * The hosting plans inside the client area (`/client/order/hosting`): the public hosting page drawn
 * in the client shell.
 */
import HostingPage from '~/pages/hosting/index.vue'

definePageMeta({ layout: 'client', middleware: 'client-auth' })
</script>
