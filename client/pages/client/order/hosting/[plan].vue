<template>
  <ClientOrderFrame>
    <HostingPlanPage />
  </ClientOrderFrame>
</template>

<script setup lang="ts">
/**
 * One hosting plan inside the client area (`/client/order/hosting/<plan>`): the public plan page drawn
 * in the client shell. It reads the same `plan` route parameter.
 */
import HostingPlanPage from '~/pages/hosting/[plan].vue'

definePageMeta({ layout: 'client', middleware: 'client-auth' })
</script>
