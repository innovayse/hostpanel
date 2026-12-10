<template>
  <!-- Cancels the client page gutter: the storefront sections bring their own padding and edge-to-edge bands. -->
  <UiBlock class="-m-4 min-w-0 sm:-m-6 lg:-m-8" data-testid="client-order-frame">
    <slot />
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ClientOrderFrame: the frame a storefront ordering page is drawn in inside the client area. The
 * page's sections already carry their own padding, so the frame takes back the gutter the client
 * layout puts around every page; `min-w-0` keeps a wide table or slider from pushing the shell wider.
 */
</script>
