<template>
  <ClientOrderFrame>
    <ProductsPage />
  </ClientOrderFrame>
</template>

<script setup lang="ts">
/**
 * The catalogue inside the client area (`/client/order`): the public products page drawn in the
 * client shell, so a signed-in customer orders without leaving it.
 */
import ProductsPage from '~/pages/products/index.vue'

definePageMeta({ layout: 'client', middleware: 'client-auth' })
</script>
