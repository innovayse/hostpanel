<template>
  <ClientOrderFrame>
    <ProductPage />
  </ClientOrderFrame>
</template>

<script setup lang="ts">
/**
 * One product family inside the client area (`/client/order/<family>`): the public family page drawn
 * in the client shell. It reads the same `product` route parameter.
 */
import ProductPage from '~/pages/products/[product].vue'

definePageMeta({ layout: 'client', middleware: 'client-auth' })
</script>
