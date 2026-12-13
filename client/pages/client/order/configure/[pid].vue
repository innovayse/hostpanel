<template>
  <ClientOrderFrame>
    <ConfigurePage />
  </ClientOrderFrame>
</template>

<script setup lang="ts">
/**
 * A plan's configure page inside the client area (`/client/order/configure/<id>`): the public configure
 * page drawn in the client shell. It reads the same `pid` route parameter.
 */
import ConfigurePage from '~/pages/configure/[pid].vue'

definePageMeta({ layout: 'client', middleware: 'client-auth' })
</script>
