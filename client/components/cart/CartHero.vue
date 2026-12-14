<template>
  <CatalogRdHero
    :eyebrow="$t('rdCatalog.cart.eyebrow')"
    :title="$t('cart.title')"
    :trust="false"
    testid="cart-hero"
  >
    <UiText size="inherit" tone="inherit" class="-mt-4 mb-6 text-rd-muted max-sm:text-sm">{{ $t('cart.subtitle') }}</UiText>
    <CheckoutOrderSteps :current="0" class="max-w-xl" />
  </CatalogRdHero>
</template>

<script setup lang="ts">
/**
 * Hero of the cart page: the redesigned storefront hero with the order steps, the cart being the first of them. The
 * page heading is the cart's own title; under the classic template the glow is hidden and the band is flat.
 */
import CatalogRdHero from '~/components/catalog/RdHero.vue'
import CheckoutOrderSteps from '~/components/checkout/OrderSteps.vue'
</script>
