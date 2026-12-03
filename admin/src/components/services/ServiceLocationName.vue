<script setup lang="ts">
/**
 * The display name of the location a service or order line's virtual server is placed in: the name the platform gives it among
 * the product's allowed locations (chosen or fixed alike), else the stored id (the names could not be read).
 */
import { toRef } from 'vue'
import UiText from '@/components/ui/UiText.vue'
import { useProductLocations } from '@/composables/useProductLocations'
import { UiTextTag } from '@/utils/ui/text'

/** Props for ServiceLocationName. */
const props = defineProps<{
  /** The product the location was offered for. */
  productId: number
  /** The stored location id. */
  locationId: string
}>()

/** The product's allowed locations, named, read once for the name lookup. */
const { nameOf } = useProductLocations(toRef(props, 'productId'))
</script>

<template>
  <UiText :as="UiTextTag.Span" data-testid="service-location-name">{{ nameOf(locationId) }}</UiText>
</template>
