<template>
  <ClientOrderFrame>
    <DomainsPage />
  </ClientOrderFrame>
</template>

<script setup lang="ts">
/**
 * The domain search inside the client area (`/client/order/domains`): the public domains page drawn in
 * the client shell; `?domain=` pre-fills the search as it does there.
 */
import DomainsPage from '~/pages/domains/index.vue'

definePageMeta({ layout: 'client', middleware: 'client-auth' })
</script>
