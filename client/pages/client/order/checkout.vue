<template>
  <ClientOrderFrame>
    <CheckoutPage />
  </ClientOrderFrame>
</template>

<script setup lang="ts">
/**
 * The checkout inside the client area (`/client/order/checkout`): the public checkout drawn in the
 * client shell, so paying for an order started there stays there too.
 */
import CheckoutPage from '~/pages/checkout/index.vue'

definePageMeta({ layout: 'client', middleware: 'client-auth' })
</script>
